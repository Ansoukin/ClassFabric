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

    /// <summary>备份归档允许展开的总字节上限（2 GB），用于防范 Zip Bomb。</summary>
    public const long MaxUncompressedBytes = 2L * 1024 * 1024 * 1024;

    /// <summary>备份归档中单个文件允许展开的字节上限（512 MB）。</summary>
    public const long MaxSingleEntryBytes = 512L * 1024 * 1024;

    /// <summary>待恢复标记有效期（24 小时），超期则自动忽略以防陈旧指令在数日后意外生效。</summary>
    public static readonly TimeSpan PendingRestoreMaxAge = TimeSpan.FromHours(24);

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
    /// 校验归档是否为合法 ClassFabric 备份：
    /// 1) 可正常打开且所有条目通过防路径穿越（Zip Slip）校验；
    /// 2) 至少包含 Settings.json / Config/ / Profiles/ 之一；
    /// 3) 流式读取白名单条目以触发 Zip CRC32 完整性校验，并严格限制单文件与总展开大小防范 Zip Bomb。
    /// </summary>
    public static bool ValidateBackupZip(string zipPath, out string failureReason) =>
        ValidateBackupZip(zipPath, out failureReason, MaxUncompressedBytes, MaxSingleEntryBytes);

    internal static bool ValidateBackupZip(
        string zipPath,
        out string failureReason,
        long maxUncompressedBytes,
        long maxSingleEntryBytes)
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
            long totalUncompressed = 0;
            var buffer = new byte[65536];

            foreach (var entry in archive.Entries)
            {
                var normalized = entry.FullName.Replace('\\', '/').TrimStart('/');
                if (string.IsNullOrWhiteSpace(normalized) || normalized.EndsWith('/'))
                {
                    continue;
                }

                var targetPath = Path.GetFullPath(Path.Combine(syntheticRoot, normalized));
                if (!PathHelpers.IsSafePath(syntheticRoot, targetPath))
                {
                    failureReason = $"Unsafe zip entry path: {entry.FullName}";
                    return false;
                }

                if (!IsAllowedRestoreEntry(normalized))
                {
                    continue;
                }

                hasRecognizedContent = true;

                if (entry.Length > maxSingleEntryBytes)
                {
                    failureReason = $"Archive entry exceeds size limit: {normalized}";
                    return false;
                }

                // 完整读取解压流并实时比对 IEEE 802.3 CRC32（.NET ZipArchive 读流不会自动校验 CRC32），
                // 同时统计真实解压字节数防止伪造 Zip 头绕过大小上限。
                long entryBytes = 0;
                var crc = 0xFFFFFFFFu;
                using var stream = entry.Open();
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    crc = UpdateCrc32(crc, buffer.AsSpan(0, read));
                    entryBytes += read;
                    totalUncompressed += read;
                    if (entryBytes > maxSingleEntryBytes)
                    {
                        failureReason = $"Archive entry exceeds uncompressed size limit: {normalized}";
                        return false;
                    }

                    if (totalUncompressed > maxUncompressedBytes)
                    {
                        failureReason = "Archive total uncompressed size exceeds limit.";
                        return false;
                    }
                }

                var actualCrc = ~crc;
                if (actualCrc != entry.Crc32)
                {
                    failureReason = $"Archive entry CRC32 mismatch (corrupted data): {normalized}";
                    return false;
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
    /// 先立即删除指令文件以杜绝异常死循环，校验 24 小时有效期与归档完整性，
    /// 备份当前数据为 PreRestore 快照后解压恢复；若恢复中途失败则自动从快照回滚。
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

        // 超过 24 小时的陈旧恢复指令直接忽略，避免用户取消重启后在数日后启动时意外被还原。
        if (request.CreatedAtUtc != default &&
            DateTime.UtcNow - DateTime.SpecifyKind(request.CreatedAtUtc, DateTimeKind.Utc) > PendingRestoreMaxAge)
        {
            if (request.DeleteSourceZipAfterRestore)
            {
                TryDeleteFile(request.BackupZipPath);
            }

            LastOutcome = new PendingBackupRestoreOutcome(
                Success: false,
                SourceLabel: sourceLabel,
                PreRestoreSnapshotPath: null,
                ErrorMessage: "Pending restore request expired.",
                RolledBack: false,
                Expired: true);
            return;
        }

        if (!ValidateBackupZip(request.BackupZipPath, out var reason))
        {
            if (request.DeleteSourceZipAfterRestore)
            {
                TryDeleteFile(request.BackupZipPath);
            }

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
                ClearRestoreDomains(rootPath);
            }

            ExtractBackupZipSafely(request.BackupZipPath, rootPath);

            if (request.DeleteSourceZipAfterRestore)
            {
                TryDeleteFile(request.BackupZipPath);
            }

            LastOutcome = new PendingBackupRestoreOutcome(true, sourceLabel, snapshotPath, null);
        }
        catch (Exception ex)
        {
            var rolledBack = false;
            if (!string.IsNullOrEmpty(snapshotPath) && File.Exists(snapshotPath))
            {
                try
                {
                    ClearRestoreDomains(rootPath);
                    ExtractBackupZipSafely(snapshotPath, rootPath);
                    rolledBack = true;
                }
                catch
                {
                    rolledBack = false;
                }
            }

            LastOutcome = new PendingBackupRestoreOutcome(false, sourceLabel, snapshotPath, ex.Message, RolledBack: rolledBack);
        }
    }

    private static bool IsAllowedRestoreEntry(string normalized) =>
        normalized.Equals("Settings.json", StringComparison.OrdinalIgnoreCase) ||
        normalized.StartsWith("Config/", StringComparison.OrdinalIgnoreCase) ||
        normalized.StartsWith("Profiles/", StringComparison.OrdinalIgnoreCase);

    private static void ClearRestoreDomains(string rootPath)
    {
        TryDeleteFile(Path.Combine(rootPath, "Settings.json"));
        TryDeleteFile(Path.Combine(rootPath, "Settings.json.bak"));
        TryDeleteDirectory(Path.Combine(rootPath, "Config"));
        TryDeleteDirectory(Path.Combine(rootPath, "Profiles"));
    }

    private static void ExtractBackupZipSafely(string zipPath, string rootPath)
    {
        var fullRoot = Path.GetFullPath(rootPath);
        using var archive = ZipFile.OpenRead(zipPath);
        long totalWritten = 0;
        var buffer = new byte[65536];

        foreach (var entry in archive.Entries)
        {
            var normalized = entry.FullName.Replace('\\', '/').TrimStart('/');
            if (string.IsNullOrWhiteSpace(normalized) || normalized.EndsWith('/'))
            {
                continue;
            }

            // 仅恢复白名单域，绝不覆盖 LocalSecrets/（保留本机 WebDAV 配置与凭据）或无关目录。
            if (!IsAllowedRestoreEntry(normalized))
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

            long entryWritten = 0;
            using var entryStream = entry.Open();
            using var fileStream = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None);
            int read;
            while ((read = entryStream.Read(buffer, 0, buffer.Length)) > 0)
            {
                entryWritten += read;
                totalWritten += read;
                if (entryWritten > MaxSingleEntryBytes || totalWritten > MaxUncompressedBytes)
                {
                    throw new InvalidDataException($"Backup archive exceeds maximum uncompressed size limit at '{normalized}'.");
                }

                fileStream.Write(buffer, 0, read);
            }
        }
    }

    private static readonly uint[] Crc32Table = CreateCrc32Table();

    private static uint[] CreateCrc32Table()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            var c = i;
            for (var k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? (0xEDB88320u ^ (c >> 1)) : (c >> 1);
            }
            table[i] = c;
        }
        return table;
    }

    private static uint UpdateCrc32(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (var b in data)
        {
            crc = Crc32Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }
        return crc;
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
