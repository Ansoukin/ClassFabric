using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClassIsland.Core;
using ClassIsland.Models.WebDav;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Services.WebDav;

/// <summary>
/// WebDAV 本机独立配置与凭据存储：
/// 配置文件与密钥独立保存在 AppRootFolderPath/LocalSecrets/ 下（不在 Settings.json、Config/、Profiles/ 中），
/// 确保任何本地/云端备份与数据迁移导出均不包含 WebDAV 账号密码，且跨设备恢复不会覆盖本机 WebDAV 配置。
/// Windows 使用系统 DPAPI（CryptProtectData）按当前用户加密；非 Windows 使用本机独立随机密钥 + AES-256-GCM。
/// </summary>
public sealed partial class WebDavCredentialStore(ILogger<WebDavCredentialStore> logger)
{
    private const string ProtectionDpapi = "dpapi";
    private const string ProtectionAesGcm = "aesgcm";
    private const int CryptProtectUiForbidden = 0x1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static readonly byte[] DpapiEntropy = Encoding.UTF8.GetBytes("ClassFabric.WebDav.Credential.v1");

    private readonly object _ioLock = new();

    public static string SecretsDirectoryPath =>
        Path.Combine(CommonDirectories.AppRootFolderPath, "LocalSecrets");

    public static string ConfigFilePath =>
        Path.Combine(SecretsDirectoryPath, "webdav.json");

    private static string FallbackKeyFilePath =>
        Path.Combine(SecretsDirectoryPath, "webdav.key");

    public WebDavBackupConfig LoadConfig() => TryLoadConfig().Config;

    /// <summary>
    /// 加载本机 WebDAV 配置并明确区分“加载成功 / 尚未创建 / 读取失败”，
    /// 供设置页与后台服务避免在瞬时读取失败时用空配置反写磁盘。
    /// </summary>
    public WebDavConfigLoadResult TryLoadConfig()
    {
        lock (_ioLock)
        {
            if (!File.Exists(ConfigFilePath))
            {
                return new WebDavConfigLoadResult(
                    WebDavConfigLoadStatus.NotFound,
                    NormalizeConfig(new WebDavBackupConfig()));
            }

            try
            {
                var json = File.ReadAllText(ConfigFilePath, Encoding.UTF8);
                var config = JsonSerializer.Deserialize<WebDavBackupConfig>(json, JsonOptions);
                if (config == null)
                {
                    return new WebDavConfigLoadResult(
                        WebDavConfigLoadStatus.Failed,
                        NormalizeConfig(new WebDavBackupConfig()),
                        "WebDAV configuration file is empty or null.");
                }

                config.Password = UnprotectSecret(config.EncryptedPassword, config.PasswordProtection);
                return new WebDavConfigLoadResult(
                    WebDavConfigLoadStatus.Loaded,
                    NormalizeConfig(config));
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "读取 WebDAV 本机配置失败，已返回失败状态以阻止自动覆盖。");
                return new WebDavConfigLoadResult(
                    WebDavConfigLoadStatus.Failed,
                    NormalizeConfig(new WebDavBackupConfig()),
                    ex.Message);
            }
        }
    }

    public void SaveConfig(WebDavBackupConfig config)
    {
        lock (_ioLock)
        {
            var normalized = NormalizeConfig(config);
            var (cipher, mode) = ProtectSecret(normalized.Password);
            normalized.EncryptedPassword = cipher;
            normalized.PasswordProtection = mode;

            Directory.CreateDirectory(SecretsDirectoryPath);
            var json = JsonSerializer.Serialize(normalized, JsonOptions);
            var tempPath = ConfigFilePath + ".tmp";
            File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tempPath, ConfigFilePath, overwrite: true);
            TryRestrictUnixPermissions(ConfigFilePath);
        }
    }

    /// <summary>
    /// 将用户自定义设备名规整为安全的跨平台文件名段（仅保留字母、数字、中文、连字符，避免斜杠/空格/下划线干扰文件名解析）。
    /// </summary>
    public static string SanitizeDeviceSlug(string? deviceName)
    {
        var raw = string.IsNullOrWhiteSpace(deviceName) ? Environment.MachineName : deviceName.Trim();
        var cleaned = InvalidSlugCharsRegex().Replace(raw, "-").Trim('-');
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            cleaned = "Device";
        }
        return cleaned.Length > 32 ? cleaned[..32].TrimEnd('-') : cleaned;
    }

    private static WebDavBackupConfig NormalizeConfig(WebDavBackupConfig config)
    {
        if (string.IsNullOrWhiteSpace(config.RemoteDirectory))
        {
            config.RemoteDirectory = "/ClassFabric/Backups";
        }

        if (string.IsNullOrWhiteSpace(config.DeviceName))
        {
            config.DeviceName = Environment.MachineName;
        }

        config.AutoUploadIntervalDays = Math.Clamp(config.AutoUploadIntervalDays, 1, 365);
        config.RemoteAutoBackupLimit = Math.Clamp(config.RemoteAutoBackupLimit, 0, 500);
        config.RemoteAutoBackupMaxAgeDays = Math.Clamp(config.RemoteAutoBackupMaxAgeDays, 0, 3650);
        return config;
    }

    private (string CipherBase64, string Mode) ProtectSecret(string? plainText)
    {
        if (string.IsNullOrEmpty(plainText))
        {
            return ("", "");
        }

        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        if (OperatingSystem.IsWindows())
        {
            var protectedBytes = DpapiProtect(plainBytes);
            return (Convert.ToBase64String(protectedBytes), ProtectionDpapi);
        }

        var aesBytes = AesGcmProtect(plainBytes);
        return (Convert.ToBase64String(aesBytes), ProtectionAesGcm);
    }

    private string UnprotectSecret(string? cipherBase64, string? mode)
    {
        if (string.IsNullOrWhiteSpace(cipherBase64))
        {
            return "";
        }

        try
        {
            var cipherBytes = Convert.FromBase64String(cipherBase64);
            byte[] plainBytes;
            if (string.Equals(mode, ProtectionDpapi, StringComparison.OrdinalIgnoreCase) && OperatingSystem.IsWindows())
            {
                plainBytes = DpapiUnprotect(cipherBytes);
            }
            else if (string.Equals(mode, ProtectionAesGcm, StringComparison.OrdinalIgnoreCase))
            {
                plainBytes = AesGcmUnprotect(cipherBytes);
            }
            else
            {
                return "";
            }

            return Encoding.UTF8.GetString(plainBytes);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "解密 WebDAV 本机密码失败，需要用户重新填写密码。");
            return "";
        }
    }

    private byte[] AesGcmProtect(byte[] plainBytes)
    {
        var key = GetOrCreateAesKey();
        var nonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize);
        var cipher = new byte[plainBytes.Length];
        var tag = new byte[AesGcm.TagByteSizes.MaxSize];
        using var aes = new AesGcm(key, AesGcm.TagByteSizes.MaxSize);
        aes.Encrypt(nonce, plainBytes, cipher, tag);

        var output = new byte[nonce.Length + tag.Length + cipher.Length];
        Buffer.BlockCopy(nonce, 0, output, 0, nonce.Length);
        Buffer.BlockCopy(tag, 0, output, nonce.Length, tag.Length);
        Buffer.BlockCopy(cipher, 0, output, nonce.Length + tag.Length, cipher.Length);
        return output;
    }

    private byte[] AesGcmUnprotect(byte[] payload)
    {
        var nonceLen = AesGcm.NonceByteSizes.MaxSize;
        var tagLen = AesGcm.TagByteSizes.MaxSize;
        if (payload.Length < nonceLen + tagLen)
        {
            throw new CryptographicException("Invalid credential payload.");
        }

        var key = GetOrCreateAesKey();
        var nonce = payload.AsSpan(0, nonceLen);
        var tag = payload.AsSpan(nonceLen, tagLen);
        var cipher = payload.AsSpan(nonceLen + tagLen);
        var plain = new byte[cipher.Length];
        using var aes = new AesGcm(key, tagLen);
        aes.Decrypt(nonce, cipher, tag, plain);
        return plain;
    }

    private static byte[] GetOrCreateAesKey()
    {
        Directory.CreateDirectory(SecretsDirectoryPath);
        if (File.Exists(FallbackKeyFilePath))
        {
            var existing = File.ReadAllBytes(FallbackKeyFilePath);
            if (existing.Length == 32)
            {
                return existing;
            }
        }

        var key = RandomNumberGenerator.GetBytes(32);
        File.WriteAllBytes(FallbackKeyFilePath, key);
        TryRestrictUnixPermissions(FallbackKeyFilePath);
        return key;
    }

    private static void TryRestrictUnixPermissions(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        catch
        {
            // 文件系统不支持 POSIX 权限时忽略
        }
    }

    private static byte[] DpapiProtect(byte[] plainBytes)
    {
        var dataIn = new DataBlob();
        var entropy = new DataBlob();
        var dataOut = new DataBlob();
        try
        {
            dataIn = AllocBlob(plainBytes);
            entropy = AllocBlob(DpapiEntropy);
            if (!CryptProtectData(ref dataIn, null, ref entropy, nint.Zero, nint.Zero, CryptProtectUiForbidden, out dataOut))
            {
                throw new CryptographicException($"CryptProtectData failed: 0x{Marshal.GetLastWin32Error():X8}");
            }

            var result = new byte[dataOut.Size];
            Marshal.Copy(dataOut.Data, result, 0, dataOut.Size);
            return result;
        }
        finally
        {
            FreeHGlobalBlob(ref dataIn);
            FreeHGlobalBlob(ref entropy);
            if (dataOut.Data != nint.Zero)
            {
                LocalFree(dataOut.Data);
            }
        }
    }

    private static byte[] DpapiUnprotect(byte[] cipherBytes)
    {
        var dataIn = new DataBlob();
        var entropy = new DataBlob();
        var dataOut = new DataBlob();
        try
        {
            dataIn = AllocBlob(cipherBytes);
            entropy = AllocBlob(DpapiEntropy);
            if (!CryptUnprotectData(ref dataIn, nint.Zero, ref entropy, nint.Zero, nint.Zero, CryptProtectUiForbidden, out dataOut))
            {
                throw new CryptographicException($"CryptUnprotectData failed: 0x{Marshal.GetLastWin32Error():X8}");
            }

            var result = new byte[dataOut.Size];
            Marshal.Copy(dataOut.Data, result, 0, dataOut.Size);
            return result;
        }
        finally
        {
            FreeHGlobalBlob(ref dataIn);
            FreeHGlobalBlob(ref entropy);
            if (dataOut.Data != nint.Zero)
            {
                LocalFree(dataOut.Data);
            }
        }
    }

    private static DataBlob AllocBlob(byte[] bytes)
    {
        var ptr = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, ptr, bytes.Length);
        return new DataBlob { Size = bytes.Length, Data = ptr };
    }

    private static void FreeHGlobalBlob(ref DataBlob blob)
    {
        if (blob.Data != nint.Zero)
        {
            Marshal.FreeHGlobal(blob.Data);
            blob.Data = nint.Zero;
            blob.Size = 0;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int Size;
        public nint Data;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(
        ref DataBlob dataIn,
        string? dataDescription,
        ref DataBlob optionalEntropy,
        nint reserved,
        nint promptStruct,
        int flags,
        out DataBlob dataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData(
        ref DataBlob dataIn,
        nint dataDescription,
        ref DataBlob optionalEntropy,
        nint reserved,
        nint promptStruct,
        int flags,
        out DataBlob dataOut);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint LocalFree(nint hMem);

    [GeneratedRegex(@"[^\p{L}\p{Nd}-]+")]
    private static partial Regex InvalidSlugCharsRegex();
}
