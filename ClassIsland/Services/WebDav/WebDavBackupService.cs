using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ClassIsland.Assets.Localization.SettingsPage.Storage;
using ClassIsland.Core;
using ClassIsland.Models.WebDav;
using ClassIsland.Services.Suite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Services.WebDav;

/// <summary>
/// WebDAV 备份与跨设备恢复编排服务（桌面端专属）：
/// - 上传节奏独立于本地启动自动备份（启动 2 分钟后检查一次 + 每 6 小时定时检查，解决常开教室大屏盲区）；
/// - 文件名采用不含文化的 ISO UTC 时间 + 设备标识，支持单设备份数与超龄天数双维度清理 Auto_ 备份；
/// - 远端恢复走下载校验 → 写入 .pending-restore.json → 重启早期冷恢复，杜绝运行期覆写冲突。
/// </summary>
public sealed partial class WebDavBackupService(
    WebDavCredentialStore credentialStore,
    WebDavClient webDavClient,
    ISuiteBusHostService suiteBusHostService,
    ILogger<WebDavBackupService> logger) : IHostedService, IDisposable
{
    private static readonly TimeSpan InitialAutoCheckDelay = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan PeriodicAutoCheckInterval = TimeSpan.FromHours(6);

    private readonly SemaphoreSlim _operationGate = new(1, 1);
    private CancellationTokenSource? _schedulerCts;
    private Task? _schedulerTask;

    /// <summary>WebDAV v1 仅在桌面端开放（Android 无冷恢复命令行且平台受限）。</summary>
    public static bool IsSupportedPlatform => !OperatingSystem.IsAndroid();

    public WebDavBackupConfig LoadConfig() => credentialStore.LoadConfig();

    public WebDavConfigLoadResult TryLoadConfig() => credentialStore.TryLoadConfig();

    public void SaveConfig(WebDavBackupConfig config) => credentialStore.SaveConfig(config);

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!IsSupportedPlatform)
        {
            return Task.CompletedTask;
        }

        _schedulerCts = new CancellationTokenSource();
        var token = _schedulerCts.Token;
        _schedulerTask = Task.Run(() => AutoUploadSchedulerLoopAsync(token), token);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_schedulerCts == null)
        {
            return;
        }

        try
        {
            await _schedulerCts.CancelAsync();
        }
        catch
        {
            // ignored
        }

        if (_schedulerTask != null)
        {
            try
            {
                await _schedulerTask.WaitAsync(TimeSpan.FromSeconds(3), cancellationToken);
            }
            catch
            {
                // ignored
            }
        }
    }

    public void Dispose()
    {
        _schedulerCts?.Dispose();
        _operationGate.Dispose();
    }

    public Task<WebDavOperationResult> TestConnectionAsync(WebDavBackupConfig config, CancellationToken ct = default) =>
        webDavClient.TestConnectionAsync(config, ct);

    public async Task<WebDavOperationResult> BackupAndUploadAsync(
        bool isAuto = false,
        WebDavBackupConfig? overrideConfig = null,
        CancellationToken ct = default)
    {
        if (!IsSupportedPlatform)
        {
            return WebDavOperationResult.Fail(Localization.WebDavErrorUnsupportedPlatform);
        }

        await _operationGate.WaitAsync(ct);
        try
        {
            var config = overrideConfig ?? credentialStore.LoadConfig();
            var deviceSlug = WebDavCredentialStore.SanitizeDeviceSlug(config.DeviceName);
            var timestamp = DateTime.UtcNow.ToString("yyyyMMddTHHmmssZ", CultureInfo.InvariantCulture);
            var prefix = isAuto ? "Auto_Backup" : "Backup";
            var remoteFileName = $"{prefix}_{deviceSlug}_{timestamp}.zip";

            var tempZipPath = Path.Combine(CommonDirectories.AppTempFolderPath, "WebDav", remoteFileName);
            try
            {
                var suiteSources = config.IncludeExtensionApps
                    ? await CollectSuiteBackupSourcesAsync(ct)
                    : [];

                await Task.Run(() =>
                    PendingBackupRestoreHelper.CreatePortableBackupZip(
                        CommonDirectories.AppRootFolderPath,
                        tempZipPath,
                        suiteSources), ct);

                var uploadResult = await webDavClient.UploadFileAsync(config, remoteFileName, tempZipPath, ct);
                if (!uploadResult.Success)
                {
                    UpdateStatusTimestamp(config, isAuto, success: false, errorMessage: uploadResult.Message);
                    return uploadResult;
                }

                UpdateStatusTimestamp(config, isAuto, success: true, errorMessage: "");

                if (isAuto)
                {
                    await CleanupRemoteAutoBackupsForCurrentDeviceAsync(config, deviceSlug, ct);
                }

                return WebDavOperationResult.Ok(string.Format(Localization.WebDavUploadSuccessFmt, remoteFileName));
            }
            finally
            {
                if (File.Exists(tempZipPath))
                {
                    try { File.Delete(tempZipPath); } catch { /* ignored */ }
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "WebDAV 打包或上传失败。");
            return WebDavOperationResult.Fail(Localization.WebDavErrorUploadFailed, ex.Message);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<(WebDavOperationResult Result, List<WebDavRemoteBackupItem> Items)> ListRemoteBackupsAsync(
        WebDavBackupConfig? overrideConfig = null,
        CancellationToken ct = default)
    {
        if (!IsSupportedPlatform)
        {
            return (WebDavOperationResult.Fail(Localization.WebDavErrorUnsupportedPlatform), []);
        }

        var config = overrideConfig ?? credentialStore.LoadConfig();
        var currentDeviceSlug = WebDavCredentialStore.SanitizeDeviceSlug(config.DeviceName);
        var (result, rawItems) = await webDavClient.ListZipFilesAsync(config, ct);
        if (!result.Success)
        {
            return (result, []);
        }

        foreach (var item in rawItems)
        {
            EnrichBackupMetadata(item, currentDeviceSlug);
        }

        var ordered = rawItems
            .OrderByDescending(i => i.BackupTimeUtc ?? i.LastModified?.UtcDateTime ?? DateTime.MinValue)
            .ThenByDescending(i => i.FileName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return (result, ordered);
    }

    public async Task<WebDavOperationResult> DeleteRemoteBackupAsync(
        string remoteFileName,
        WebDavBackupConfig? overrideConfig = null,
        CancellationToken ct = default)
    {
        if (!IsSupportedPlatform)
        {
            return WebDavOperationResult.Fail(Localization.WebDavErrorUnsupportedPlatform);
        }

        var config = overrideConfig ?? credentialStore.LoadConfig();
        return await webDavClient.DeleteFileAsync(config, remoteFileName, ct);
    }

    /// <summary>
    /// 下载远端备份至本地 Backups/ 目录并校验归档合法性，写入 .pending-restore.json；
    /// 随后由调用方触发应用重启，在启动极早期完成冷恢复（自带 PreRestore 快照）。
    /// </summary>
    public async Task<WebDavOperationResult> StageRemoteRestoreAsync(
        WebDavRemoteBackupItem item,
        int restoreMode,
        WebDavBackupConfig? overrideConfig = null,
        CancellationToken ct = default)
    {
        if (!IsSupportedPlatform)
        {
            return WebDavOperationResult.Fail(Localization.WebDavErrorUnsupportedPlatform);
        }

        await _operationGate.WaitAsync(ct);
        try
        {
            var config = overrideConfig ?? credentialStore.LoadConfig();
            var safeFileName = Path.GetFileName(item.FileName);
            if (string.IsNullOrWhiteSpace(safeFileName) || !safeFileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                return WebDavOperationResult.Fail(Localization.WebDavErrorInvalidArchive);
            }

            var backupsDir = Path.Combine(CommonDirectories.AppRootFolderPath, "Backups");
            Directory.CreateDirectory(backupsDir);
            var localZipPath = Path.Combine(backupsDir, $"WebDav_{safeFileName}");

            var downloadResult = await webDavClient.DownloadFileAsync(config, safeFileName, localZipPath, ct);
            if (!downloadResult.Success)
            {
                return downloadResult;
            }

            if (!PendingBackupRestoreHelper.ValidateBackupZip(localZipPath, out var reason))
            {
                try { File.Delete(localZipPath); } catch { /* ignored */ }
                logger.LogWarning("下载的 WebDAV 备份归档校验未通过：{Reason}", reason);
                return WebDavOperationResult.Fail(Localization.WebDavErrorInvalidArchive, reason);
            }

            if (config.IncludeExtensionApps)
            {
                var includedSuites = PendingBackupRestoreHelper.GetIncludedSuiteAppIds(localZipPath);
                if (includedSuites.Count > 0)
                {
                    await NotifySuitesPrepareRestoreAsync(includedSuites, ct);
                }
            }

            PendingBackupRestoreHelper.WritePendingRestore(new PendingBackupRestoreRequest
            {
                BackupZipPath = localZipPath,
                RestoreMode = restoreMode,
                SourceLabel = safeFileName,
                CreatedAtUtc = DateTime.UtcNow,
                DeleteSourceZipAfterRestore = true,
                RestoreExtensionApps = config.IncludeExtensionApps
            });

            return WebDavOperationResult.Ok(Localization.WebDavRestoreStagedSuccess);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "准备 WebDAV 远端恢复失败。");
            return WebDavOperationResult.Fail(Localization.WebDavErrorDownloadFailed, ex.Message);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    private async Task<List<SuiteBackupSource>> CollectSuiteBackupSourcesAsync(CancellationToken ct)
    {
        var sources = new List<SuiteBackupSource>();
        try
        {
            var entries = await suiteBusHostService.RefreshRegistryEntriesAsync(ct);
            foreach (var entry in entries)
            {
                if (string.IsNullOrWhiteSpace(entry.DataDir) || !Directory.Exists(entry.DataDir))
                {
                    continue;
                }

                IReadOnlyList<string>? includePatterns = entry.BackupInclude;
                try
                {
                    using var prepareCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    prepareCts.CancelAfter(TimeSpan.FromSeconds(3));
                    var prepared = await suiteBusHostService.PreparePeerBackupAsync(entry.AppId, prepareCts.Token);
                    if (prepared is { Ready: true, IncludePatterns.Count: > 0 })
                    {
                        includePatterns = prepared.IncludePatterns;
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    // 单一拓展应用未响应时降级使用其注册表白名单，绝不阻断主程序备份。
                    logger.LogDebug(ex, "向拓展应用 {AppId} 请求备份刷盘未成功，将按注册表白名单继续打包。", entry.AppId);
                }

                if (includePatterns is { Count: > 0 })
                {
                    sources.Add(new SuiteBackupSource(entry.AppId, entry.DataDir, includePatterns));
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "收集拓展应用备份清单失败，本次仅备份主程序数据。");
        }

        return sources;
    }

    private async Task NotifySuitesPrepareRestoreAsync(IReadOnlyList<string> appIds, CancellationToken ct)
    {
        var notifiedAny = false;
        foreach (var appId in appIds)
        {
            try
            {
                using var prepareCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                prepareCts.CancelAfter(TimeSpan.FromSeconds(4));
                var resp = await suiteBusHostService.PreparePeerRestoreAsync(
                    appId,
                    "ClassFabric WebDAV backup restore",
                    prepareCts.Token);
                if (resp is not null)
                {
                    notifiedAny = true;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                logger.LogDebug(ex, "通知拓展应用 {AppId} 准备冷恢复失败或超时，冷恢复阶段将由排他文件锁保护。", appId);
            }
        }

        if (notifiedAny)
        {
            // 留出短暂窗口让拓展应用完成正常退出并释放目录句柄。
            try { await Task.Delay(500, ct); } catch { /* ignored */ }
        }
    }

    /// <summary>
    /// 仅按本机设备标识清理超额/超龄的远端自动备份（Auto_Backup_{deviceSlug}_*.zip），
    /// 永不删除用户手动备份，也绝不干涉其它设备上传的备份。
    /// </summary>
    private async Task CleanupRemoteAutoBackupsForCurrentDeviceAsync(
        WebDavBackupConfig config,
        string deviceSlug,
        CancellationToken ct)
    {
        if (config.RemoteAutoBackupLimit <= 0 && config.RemoteAutoBackupMaxAgeDays <= 0)
        {
            return;
        }

        try
        {
            var (listResult, items) = await ListRemoteBackupsAsync(config, ct);
            if (!listResult.Success)
            {
                return;
            }

            var myAutoBackups = items
                .Where(i => i.IsAuto && i.IsCurrentDevice)
                .OrderByDescending(i => i.BackupTimeUtc ?? i.LastModified?.UtcDateTime ?? DateTime.MinValue)
                .ToList();

            var cutoffUtc = config.RemoteAutoBackupMaxAgeDays > 0
                ? DateTime.UtcNow.AddDays(-config.RemoteAutoBackupMaxAgeDays)
                : (DateTime?)null;

            var toDelete = new List<WebDavRemoteBackupItem>();
            for (var index = 0; index < myAutoBackups.Count; index++)
            {
                var candidate = myAutoBackups[index];
                var overCount = config.RemoteAutoBackupLimit > 0 && index >= config.RemoteAutoBackupLimit;
                var itemTimeUtc = candidate.BackupTimeUtc ?? candidate.LastModified?.UtcDateTime;
                var overAge = cutoffUtc != null && itemTimeUtc != null && itemTimeUtc.Value < cutoffUtc.Value;

                // 始终至少保留本机最新的一份自动备份，防止刚上传或长期仅有一份时被误删。
                if (index > 0 && (overCount || overAge))
                {
                    toDelete.Add(candidate);
                }
            }

            foreach (var old in toDelete)
            {
                var delRes = await webDavClient.DeleteFileAsync(config, old.FileName, ct);
                if (!delRes.Success)
                {
                    logger.LogWarning("清理旧 WebDAV 自动备份 {FileName} 失败：{Message}", old.FileName, delRes.Message);
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "清理远端旧 WebDAV 自动备份时发生异常。");
        }
    }

    private async Task AutoUploadSchedulerLoopAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(InitialAutoCheckDelay, ct);
            await TryRunAutoUploadIfDueAsync(ct);

            using var timer = new PeriodicTimer(PeriodicAutoCheckInterval);
            while (await timer.WaitForNextTickAsync(ct))
            {
                await TryRunAutoUploadIfDueAsync(ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // 应用退出正常取消
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "WebDAV 自动上传调度循环异常退出。");
        }
    }

    private async Task TryRunAutoUploadIfDueAsync(CancellationToken ct)
    {
        try
        {
            var loadResult = credentialStore.TryLoadConfig();
            if (loadResult.Status != WebDavConfigLoadStatus.Loaded)
            {
                return;
            }

            var config = loadResult.Config;
            if (!config.IsEnabled || !config.IsAutoUploadEnabled || string.IsNullOrWhiteSpace(config.ServerUrl))
            {
                return;
            }

            var interval = TimeSpan.FromDays(Math.Max(1, config.AutoUploadIntervalDays));
            if (config.LastAutoUploadTime != null && DateTime.Now - config.LastAutoUploadTime.Value < interval)
            {
                return;
            }

            logger.LogInformation("已到 WebDAV 自动备份上传周期，开始后台打包上传。");
            var result = await BackupAndUploadAsync(isAuto: true, overrideConfig: config, ct: ct);
            if (!result.Success)
            {
                logger.LogWarning("WebDAV 后台自动上传失败：{Message} ({Detail})", result.Message, result.TechnicalDetail);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "检查或执行 WebDAV 后台自动上传时异常。");
        }
    }

    private void UpdateStatusTimestamp(WebDavBackupConfig currentConfig, bool isAuto, bool success, string errorMessage)
    {
        try
        {
            var loadResult = credentialStore.TryLoadConfig();
            // 若配置文件读取失败或尚未创建，绝不反写磁盘，避免在瞬时锁文件场景下用空配置覆盖真实配置。
            if (loadResult.Status != WebDavConfigLoadStatus.Loaded)
            {
                return;
            }

            var persisted = loadResult.Config;
            if (string.IsNullOrWhiteSpace(persisted.ServerUrl) && !string.IsNullOrWhiteSpace(currentConfig.ServerUrl))
            {
                return;
            }

            if (success)
            {
                if (isAuto)
                {
                    persisted.LastAutoUploadTime = DateTime.Now;
                }
                else
                {
                    persisted.LastManualUploadTime = DateTime.Now;
                }
                persisted.LastErrorMessage = "";
            }
            else
            {
                persisted.LastErrorMessage = errorMessage;
            }

            credentialStore.SaveConfig(persisted);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "回写 WebDAV 上传状态失败。");
        }
    }

    /// <summary>
    /// 从标准文件名（Auto_Backup_{device}_{yyyyMMddTHHmmssZ}.zip 或 Backup_{device}_{yyyyMMddTHHmmssZ}.zip）解析元数据。
    /// </summary>
    public static void EnrichBackupMetadata(WebDavRemoteBackupItem item, string currentDeviceSlug)
    {
        var match = BackupFileNameRegex().Match(item.FileName);
        if (match.Success)
        {
            item.IsAuto = match.Groups["auto"].Success;
            item.DeviceName = match.Groups["device"].Value;
            item.IsCurrentDevice = string.Equals(item.DeviceName, currentDeviceSlug, StringComparison.OrdinalIgnoreCase);
            if (DateTime.TryParseExact(
                    match.Groups["ts"].Value,
                    "yyyyMMdd'T'HHmmss'Z'",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var parsedUtc))
            {
                item.BackupTimeUtc = parsedUtc;
            }
            return;
        }

        item.IsAuto = item.FileName.StartsWith("Auto_", StringComparison.OrdinalIgnoreCase);
        item.DeviceName = "";
        item.IsCurrentDevice = false;
    }

    [GeneratedRegex(@"^(?<auto>Auto_)?Backup_(?<device>[^_]+)_(?<ts>\d{8}T\d{6}Z)\.zip$", RegexOptions.IgnoreCase)]
    private static partial Regex BackupFileNameRegex();
}
