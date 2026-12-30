using System;
using System.Text.Json.Serialization;
using ClassIsland.Helpers;

namespace ClassIsland.Models.WebDav;

/// <summary>
/// WebDAV 备份本机独立配置（存于 LocalSecrets/webdav.json，绝不写入 Settings.json 或备份归档）。
/// </summary>
public class WebDavBackupConfig
{
    public bool IsEnabled { get; set; }

    public string ServerUrl { get; set; } = "";

    public string Username { get; set; } = "";

    /// <summary>密码密文（Base64），由 WebDavCredentialStore 负责加解密。</summary>
    public string EncryptedPassword { get; set; } = "";

    /// <summary>凭据保护模式：dpapi / aesgcm / 空串。</summary>
    public string PasswordProtection { get; set; } = "";

    public string RemoteDirectory { get; set; } = "/ClassFabric/Backups";

    public string DeviceName { get; set; } = Environment.MachineName;

    public bool IsAutoUploadEnabled { get; set; }

    public int AutoUploadIntervalDays { get; set; } = 3;

    /// <summary>本机设备远端保留的自动备份份数；0 表示不按份数限制。</summary>
    public int RemoteAutoBackupLimit { get; set; } = 10;

    /// <summary>本机设备远端自动备份保留天数；0 表示不按天数限制。</summary>
    public int RemoteAutoBackupMaxAgeDays { get; set; } = 60;

    /// <summary>备份与恢复时是否一并包含已接入拓展应用的轻量配置与名单（不包含板书与临时照片）。</summary>
    public bool IncludeExtensionApps { get; set; } = true;

    public DateTime? LastAutoUploadTime { get; set; }

    public DateTime? LastManualUploadTime { get; set; }

    public string LastErrorMessage { get; set; } = "";

    /// <summary>运行期内存明文密码，绝不直接序列化落盘。</summary>
    [JsonIgnore]
    public string Password { get; set; } = "";
}

/// <summary>
/// 远端 WebDAV 备份目录中的单份备份归档信息。
/// </summary>
public class WebDavRemoteBackupItem
{
    public string FileName { get; set; } = "";

    public long SizeBytes { get; set; }

    public string FormattedSize => SizeBytes >= 0 ? StorageSizeHelper.FormatSize((ulong)SizeBytes) : "-";

    public DateTimeOffset? LastModified { get; set; }

    public bool IsAuto { get; set; }

    public string DeviceName { get; set; } = "";

    public DateTime? BackupTimeUtc { get; set; }

    public DateTime? BackupTimeLocal => BackupTimeUtc?.ToLocalTime() ?? LastModified?.LocalDateTime;

    public string DisplayTime => BackupTimeLocal?.ToString("yyyy-MM-dd HH:mm:ss") ?? "-";

    public bool IsCurrentDevice { get; set; }
}

/// <summary>
/// WebDAV 操作结果（用户友好文案 + 可选诊断详情）。
/// </summary>
public sealed record WebDavOperationResult(bool Success, string Message, string? TechnicalDetail = null)
{
    public static WebDavOperationResult Ok(string message) => new(true, message);

    public static WebDavOperationResult Fail(string message, string? technicalDetail = null) =>
        new(false, message, technicalDetail);
}

/// <summary>
/// WebDAV 本机配置文件加载状态，用于区分“首次未配置”与“已有文件但读取失败”，防止瞬时读失败触发自动保存冲掉真实配置。
/// </summary>
public enum WebDavConfigLoadStatus
{
    Loaded,
    NotFound,
    Failed
}

/// <summary>
/// WebDAV 本机配置加载结果。
/// </summary>
public sealed record WebDavConfigLoadResult(
    WebDavConfigLoadStatus Status,
    WebDavBackupConfig Config,
    string? ErrorMessage = null)
{
    public bool IsLoadFailed => Status == WebDavConfigLoadStatus.Failed;
}

/// <summary>
/// 重启早期冷恢复指令（写于 AppRootFolderPath/.pending-restore.json，应用启动早期读取并立即删除）。
/// </summary>
public class PendingBackupRestoreRequest
{
    public string BackupZipPath { get; set; } = "";

    /// <summary>0 = 覆盖合并；1 = 清空后完全恢复。</summary>
    public int RestoreMode { get; set; }

    public string SourceLabel { get; set; } = "";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>恢复成功后是否自动清理暂存的源备份包（如 Backups/WebDav_*.zip）。</summary>
    public bool DeleteSourceZipAfterRestore { get; set; }

    /// <summary>是否同时恢复归档中包含的拓展应用轻量配置与名单。</summary>
    public bool RestoreExtensionApps { get; set; } = true;
}

/// <summary>
/// 参与联合备份的拓展应用源目录与轻量白名单规则。
/// </summary>
public sealed record SuiteBackupSource(
    string AppId,
    string DataDir,
    System.Collections.Generic.IReadOnlyList<string> IncludePatterns);

/// <summary>
/// 冷恢复执行结果，供主程序进入界面后向用户展示结果提示。
/// </summary>
public sealed record PendingBackupRestoreOutcome(
    bool Success,
    string SourceLabel,
    string? PreRestoreSnapshotPath,
    string? ErrorMessage,
    bool RolledBack = false,
    bool Expired = false);
