using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using ClassIsland.Core;
using ClassIsland.Core.Helpers;
using ClassIsland.Models.WebDav;

namespace ClassIsland.Services.WebDav;

/// <summary>
/// 跨平台安全备份归档工具与重启早期冷恢复执行器：
/// 在 App.Initialize() 的 ActivateAppDirectories() 之后、DI 与 SettingsService 加载之前执行，
/// 彻底避免运行期覆盖 Settings.json 被退出保存反冲覆盖；同时在恢复前强制保留本地 PreRestore 快照。
/// </summary>
public static class PendingBackupRestoreHelper
{
    public const string PendingRestoreFileName = ".pending-restore.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static string PendingRestoreFilePath =>
        Path.Combine(CommonDirectories.AppRootFolderPath, PendingRestoreFileName);

    /// <summary>本次启动是否执行了冷恢复及其结果（供主窗口就绪后展示友好提示）。</summary>
    public static PendingBackupRestoreOutcome? LastOutcome { get; private set; }

    public static void ClearOutcome() => LastOutcome = null;

    /// <summary>
    /// 使用跨平台正斜杠（/）创建标准备份 zip（包含 Settings.json、Config/**、Profiles/**），
    /// 明确不打包 LocalSecrets/、Backups/、Cache/、Logs/、Plugins/。
    /// </summary>
    public static void CreatePortableBackupZip(string rootPath, string destinationZipPath)
    {
        var fullRoot = Path.GetFullPath(rootPath);
        var destDir = Path.GetDirectoryName(destinationZipPath);
        if (!string.IsNullOrEmpty(destDir))
        {
            Directory.CreateDirectory(destDir);
        }

        var tempZipPath = destinationZipPath + ".creating";
        try
        {
            using (var zipStream = new FileStream(tempZipPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create))
            {
                var settingsPath = Path.Combine(fullRoot, "Settings.json");
                if (File.Exists(settingsPath))
                {
                    archive.CreateEntryFromFile(settingsPath, "Settings.json", CompressionLevel.Optimal);
                }

                string[] folders = ["Config", "Profiles"];
                foreach (var folder in folders)
                {
                    var folderPath = Path.Combine(fullRoot, folder);
                    if (!Directory.Exists(folderPath))
                    {
                        continue;
                    }

                    foreach (var file in Directory.EnumerateFiles(folderPath, "*", SearchOption.AllDirectories))
                    {
                        var relative = Path.GetRelativePath(fullRoot, file).Replace('\\', '/');
                        archive.CreateEntryFromFile(file, relative, CompressionLevel.Optimal);
                    }
                }
            }

            File.Move(tempZipPath, destinationZipPath, overwrite: true);
        }
        catch
        {
            if (File.Exists(tempZipPath))
            {
                try { File.Delete(tempZipPath); } catch { /* ignored */ }
            }
            throw;
        }
    }

    /// <summary>
    /// 校验归档是否为合法 ClassFabric 备份：可正常打开、所有条目通过防路径穿越校验、
    /// 且至少包含 Settings.json / Config/ / Profiles/ 之一，同时不包含 LocalSecrets/ 覆盖项。
    /// </summary>
    public static bool ValidateBackupZip(string zipPath, out string failureReason)
    {
        failureReason = "";
        if (!File.Exists(zipPath))
        {
            failureReason = "Backup file does not exist.";
            return false;
        }

        try
        {
            using var archive = ZipFile.OpenRead(zipPath);
            var hasRecognizedContent = false;
            var syntheticRoot = Path.GetFullPath(CommonDirectories.AppRootFolderPath);

            foreach (var entry in archive.Entries)
            {
                var normalized = entry.FullName.Replace('\\', '/').TrimStart('/');
                if (string.IsNullOrWhiteSpace(normalized))
                {
                    continue;
                }

                // 跳过目录项
                if (normalized.EndsWith('/'))
                {
                    continue;
                }

                var targetPath = Path.GetFullPath(Path.Combine(syntheticRoot, normalized));
                if (!PathHelpers.IsSafePath(syntheticRoot, targetPath))
                {
                    failureReason = $"Unsafe zip entry path: {entry.FullName}";
                    return false;
                }

                if (normalized.Equals("Settings.json", StringComparison.OrdinalIgnoreCase) ||
                    normalized.StartsWith("Config/", StringComparison.OrdinalIgnoreCase) ||
                    normalized.StartsWith("Profiles/", StringComparison.OrdinalIgnoreCase))
                {
                    hasRecognizedContent = true;
                }
            }

            if (!hasRecognizedContent)
            {
                failureReason = "Archive does not contain Settings.json, Config/, or Profiles/.";
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            failureReason = ex.Message;
            return false;
        }
    }

    public static void WritePendingRestore(PendingBackupRestoreRequest request)
    {
        var json = JsonSerializer.Serialize(request, JsonOptions);
        var tempPath = PendingRestoreFilePath + ".tmp";
        File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(tempPath, PendingRestoreFilePath, overwrite: true);
    }

    /// <summary>
    /// 启动极早期钩子：检测并消费 .pending-restore.json。
    /// 先立即删除指令文件以杜绝异常死循环，再备份当前数据为 PreRestore 快照后解压恢复。
    /// </summary>
    public static void ApplyIfPending()
    {
        var markerPath = PendingRestoreFilePath;
        if (!File.Exists(markerPath))
        {
            return;
        }

        PendingBackupRestoreRequest? request;
        try
        {
            var json = File.ReadAllText(markerPath, Encoding.UTF8);
            request = JsonSerializer.Deserialize<PendingBackupRestoreRequest>(json, JsonOptions);
        }
        catch (Exception ex)
        {
            TryDeleteFile(markerPath);
            LastOutcome = new PendingBackupRestoreOutcome(false, "", null, ex.Message);
            return;
        }
        finally
        {
            // 无论解析成败均立刻摘除指令文件，确保绝不阻断下次启动。
            TryDeleteFile(markerPath);
        }

        if (request == null || string.IsNullOrWhiteSpace(request.BackupZipPath))
        {
            return;
        }

        var sourceLabel = string.IsNullOrWhiteSpace(request.SourceLabel)
            ? Path.GetFileName(request.BackupZipPath)
            : request.SourceLabel;

        if (!ValidateBackupZip(request.BackupZipPath, out var reason))
        {
            LastOutcome = new PendingBackupRestoreOutcome(false, sourceLabel, null, reason);
            return;
        }

        var rootPath = Path.GetFullPath(CommonDirectories.AppRootFolderPath);
        string? snapshotPath = null;
        try
        {
            var backupsDir = Path.Combine(rootPath, "Backups");
            Directory.CreateDirectory(backupsDir);
            var timestamp = DateTime.UtcNow.ToString("yyyyMMddTHHmmssZ", CultureInfo.InvariantCulture);
            snapshotPath = Path.Combine(backupsDir, $"PreRestore_{timestamp}.zip");
            CreatePortableBackupZip(rootPath, snapshotPath);

            if (request.RestoreMode == 1)
            {
                TryDeleteFile(Path.Combine(rootPath, "Settings.json"));
                TryDeleteFile(Path.Combine(rootPath, "Settings.json.bak"));
                TryDeleteDirectory(Path.Combine(rootPath, "Config"));
                TryDeleteDirectory(Path.Combine(rootPath, "Profiles"));
            }

            ExtractBackupZipSafely(request.BackupZipPath, rootPath);
            LastOutcome = new PendingBackupRestoreOutcome(true, sourceLabel, snapshotPath, null);
        }
        catch (Exception ex)
        {
            LastOutcome = new PendingBackupRestoreOutcome(false, sourceLabel, snapshotPath, ex.Message);
        }
    }

    private static void ExtractBackupZipSafely(string zipPath, string rootPath)
    {
        var fullRoot = Path.GetFullPath(rootPath);
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            var normalized = entry.FullName.Replace('\\', '/').TrimStart('/');
            if (string.IsNullOrWhiteSpace(normalized) || normalized.EndsWith('/'))
            {
                continue;
            }

            // 仅恢复白名单域，绝不覆盖 LocalSecrets/（保留本机 WebDAV 配置与凭据）或无关目录。
            var allowed = normalized.Equals("Settings.json", StringComparison.OrdinalIgnoreCase) ||
                          normalized.StartsWith("Config/", StringComparison.OrdinalIgnoreCase) ||
                          normalized.StartsWith("Profiles/", StringComparison.OrdinalIgnoreCase);
            if (!allowed)
            {
                continue;
            }

            var relativeOsPath = normalized.Replace('/', Path.DirectorySeparatorChar);
            var destPath = Path.GetFullPath(Path.Combine(fullRoot, relativeOsPath));
            if (!PathHelpers.IsSafePath(fullRoot, destPath))
            {
                continue;
            }

            var destDir = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(destDir))
            {
                Directory.CreateDirectory(destDir);
            }

            entry.ExtractToFile(destPath, overwrite: true);
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // ignored
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }
        catch
        {
            // ignored
        }
    }
}
