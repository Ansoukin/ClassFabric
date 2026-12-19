using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using ClassIsland.Assets.Localization.SettingsPage.Storage;
using ClassIsland.Core;
using ClassIsland.Models.WebDav;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Services.WebDav;

/// <summary>
/// 轻量标准 RFC 4918 WebDAV 客户端（零第三方依赖，基于 .NET HttpClient）：
/// 支持 PROPFIND / MKCOL / PUT / MOVE / GET / DELETE，兼容坚果云、Nextcloud、群晖、飞牛 NAS、Alist 等主流服务端。
/// 强制 HTTPS（仅允许本地或局域网私有网段 HTTP），不提供关闭 TLS 证书校验的开关。
/// </summary>
public sealed class WebDavClient : IDisposable
{
    private static readonly HttpMethod PropfindMethod = new("PROPFIND");
    private static readonly HttpMethod MkcolMethod = new("MKCOL");
    private static readonly HttpMethod MoveMethod = new("MOVE");

    private const string PropfindBody = """
        <?xml version="1.0" encoding="utf-8"?>
        <d:propfind xmlns:d="DAV:">
          <d:prop>
            <d:displayname />
            <d:getcontentlength />
            <d:getlastmodified />
            <d:resourcetype />
          </d:prop>
        </d:propfind>
        """;

    private static readonly TimeSpan MetadataTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan TransferTimeout = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan CleanupTimeout = TimeSpan.FromSeconds(10);
    private const int MaxRetryAttempts = 3;
    public const long MaxDownloadBytes = 512L * 1024 * 1024;

    private readonly HttpClient _httpClient;
    private readonly ILogger<WebDavClient> _logger;

    public WebDavClient(ILogger<WebDavClient> logger)
    {
        _logger = logger;
        // 禁用自动重定向以防跨主机重定向时泄漏 Basic Authorization 凭据。
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All
        };
        _httpClient = new HttpClient(handler)
        {
            // 按单次请求类型分别控制超时（元数据 30 秒，上传/下载 5 分钟）。
            Timeout = Timeout.InfiniteTimeSpan
        };
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd($"ClassFabric/{SanitizeUserAgentVersion(AppBase.AppVersion)}");
    }

    public void Dispose() => _httpClient.Dispose();

    /// <summary>
    /// 校验并规范化服务器地址。仅允许 HTTPS，或本地/局域网私有网段 HTTP；公网明文 HTTP 直接拒绝。
    /// </summary>
    public static bool TryValidateServerUri(string? serverUrl, out Uri? normalizedBaseUri, out bool isLocalHttp, out string errorMessage)
    {
        normalizedBaseUri = null;
        isLocalHttp = false;
        errorMessage = "";

        if (string.IsNullOrWhiteSpace(serverUrl))
        {
            errorMessage = Localization.WebDavErrorServerUrlEmpty;
            return false;
        }

        var trimmed = serverUrl.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            errorMessage = Localization.WebDavErrorServerUrlInvalid;
            return false;
        }

        if (uri.Scheme == Uri.UriSchemeHttp)
        {
            if (!IsPrivateOrLoopbackHost(uri.Host))
            {
                errorMessage = Localization.WebDavErrorHttpsRequired;
                return false;
            }
            isLocalHttp = true;
        }

        var builder = new UriBuilder(uri)
        {
            Query = "",
            Fragment = ""
        };
        if (!builder.Path.EndsWith('/'))
        {
            builder.Path += "/";
        }

        normalizedBaseUri = builder.Uri;
        return true;
    }

    public async Task<WebDavOperationResult> TestConnectionAsync(WebDavBackupConfig config, CancellationToken ct = default)
    {
        if (!TryValidateServerUri(config.ServerUrl, out var baseUri, out var isLocalHttp, out var urlError) || baseUri == null)
        {
            return WebDavOperationResult.Fail(urlError);
        }

        try
        {
            // 严格只读：仅用 PROPFIND Depth:0 探测根入口与目标目录，不在测试连接时执行 MKCOL 建目录。
            using var rootResp = await SendWithRetryAsync(
                () => CreatePropfindRequest(baseUri, config, depth: "0"),
                MetadataTimeout,
                HttpCompletionOption.ResponseContentRead,
                ct);
            if (!IsPropfindSuccess(rootResp.StatusCode))
            {
                return MapHttpError(rootResp.StatusCode, baseUri.ToString());
            }

            var directoryNotCreatedYet = false;
            if (SplitRemoteSegments(config.RemoteDirectory).Length > 0)
            {
                var dirUri = BuildDirectoryUri(baseUri, config.RemoteDirectory);
                using var dirResp = await SendWithRetryAsync(
                    () => CreatePropfindRequest(dirUri, config, depth: "0"),
                    MetadataTimeout,
                    HttpCompletionOption.ResponseContentRead,
                    ct);
                if (dirResp.StatusCode == HttpStatusCode.NotFound)
                {
                    directoryNotCreatedYet = true;
                }
                else if (!IsPropfindSuccess(dirResp.StatusCode))
                {
                    return MapHttpError(dirResp.StatusCode, dirUri.ToString());
                }
            }

            var msg = (isLocalHttp, directoryNotCreatedYet) switch
            {
                (true, true) => Localization.WebDavTestSuccessLocalHttpDirNotCreated,
                (true, false) => Localization.WebDavTestSuccessLocalHttp,
                (false, true) => Localization.WebDavTestSuccessDirNotCreated,
                (false, false) => Localization.WebDavTestSuccess
            };
            return WebDavOperationResult.Ok(msg);
        }
        catch (Exception ex)
        {
            return MapException(ex, "TestConnection");
        }
    }

    public async Task<WebDavOperationResult> UploadFileAsync(
        WebDavBackupConfig config,
        string remoteFileName,
        string localFilePath,
        CancellationToken ct = default)
    {
        if (!TryValidateServerUri(config.ServerUrl, out var baseUri, out _, out var urlError) || baseUri == null)
        {
            return WebDavOperationResult.Fail(urlError);
        }

        Uri? tempUri = null;
        var tempUploaded = false;
        try
        {
            var ensure = await EnsureDirectoryExistsAsync(baseUri, config, ct);
            if (!ensure.Success)
            {
                return ensure;
            }

            var targetUri = BuildFileUri(baseUri, config.RemoteDirectory, remoteFileName);
            var tempFileName = remoteFileName + ".tmp";
            tempUri = BuildFileUri(baseUri, config.RemoteDirectory, tempFileName);

            // 先传临时文件再 MOVE 原子落盘，避免中途断网留下残缺 .zip；
            // 若服务端不支持 MOVE（如部分精简/代理挂载 WebDAV），则清理临时文件并降级直 PUT。
            using var tempPutResp = await PutFileWithRetryAsync(tempUri, localFilePath, config, ct);
            if (!tempPutResp.IsSuccessStatusCode)
            {
                await TryDeleteSilentAsync(tempUri, config);
                return MapHttpError(tempPutResp.StatusCode, tempUri.ToString());
            }

            tempUploaded = true;

            using var moveResp = await SendWithRetryAsync(
                () =>
                {
                    var moveReq = CreateRequest(MoveMethod, tempUri, config);
                    moveReq.Headers.TryAddWithoutValidation("Destination", targetUri.AbsoluteUri);
                    moveReq.Headers.TryAddWithoutValidation("Overwrite", "T");
                    return moveReq;
                },
                MetadataTimeout,
                HttpCompletionOption.ResponseContentRead,
                ct);
            if (moveResp.IsSuccessStatusCode)
            {
                tempUploaded = false;
                return WebDavOperationResult.Ok(Localization.WebDavUploadSuccess);
            }

            _logger.LogInformation("WebDAV 服务端对 MOVE 返回 {StatusCode}，已降级为直接 PUT 上传。", (int)moveResp.StatusCode);
            await TryDeleteSilentAsync(tempUri, config);
            tempUploaded = false;

            using var directPutResp = await PutFileWithRetryAsync(targetUri, localFilePath, config, ct);
            if (!directPutResp.IsSuccessStatusCode)
            {
                return MapHttpError(directPutResp.StatusCode, targetUri.ToString());
            }

            return WebDavOperationResult.Ok(Localization.WebDavUploadSuccess);
        }
        catch (Exception ex)
        {
            if (tempUri != null && tempUploaded)
            {
                await TryDeleteSilentAsync(tempUri, config);
            }
            return MapException(ex, "UploadFile");
        }
    }

    public async Task<(WebDavOperationResult Result, List<WebDavRemoteBackupItem> Items)> ListZipFilesAsync(
        WebDavBackupConfig config,
        CancellationToken ct = default)
    {
        if (!TryValidateServerUri(config.ServerUrl, out var baseUri, out _, out var urlError) || baseUri == null)
        {
            return (WebDavOperationResult.Fail(urlError), []);
        }

        try
        {
            var dirUri = BuildDirectoryUri(baseUri, config.RemoteDirectory);
            using var resp = await SendWithRetryAsync(
                () => CreatePropfindRequest(dirUri, config, depth: "1"),
                MetadataTimeout,
                HttpCompletionOption.ResponseContentRead,
                ct);
            if (resp.StatusCode == HttpStatusCode.NotFound)
            {
                // 目录尚未创建时视为空列表而非致命错误
                return (WebDavOperationResult.Ok(Localization.WebDavListEmpty), []);
            }

            if (!IsPropfindSuccess(resp.StatusCode))
            {
                return (MapHttpError(resp.StatusCode, dirUri.ToString()), []);
            }

            var xmlText = await resp.Content.ReadAsStringAsync(ct);
            var items = ParsePropfindResponse(xmlText, dirUri);
            return (WebDavOperationResult.Ok(""), items);
        }
        catch (Exception ex)
        {
            return (MapException(ex, "ListFiles"), []);
        }
    }

    public async Task<WebDavOperationResult> DownloadFileAsync(
        WebDavBackupConfig config,
        string remoteFileName,
        string localDestinationPath,
        CancellationToken ct = default)
    {
        if (!TryValidateServerUri(config.ServerUrl, out var baseUri, out _, out var urlError) || baseUri == null)
        {
            return WebDavOperationResult.Fail(urlError);
        }

        try
        {
            var fileUri = BuildFileUri(baseUri, config.RemoteDirectory, remoteFileName);
            var dir = Path.GetDirectoryName(localDestinationPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var tempPath = localDestinationPath + ".downloading";
            Exception? lastException = null;

            for (var attempt = 1; attempt <= MaxRetryAttempts; attempt++)
            {
                try
                {
                    using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    attemptCts.CancelAfter(TransferTimeout);
                    var attemptCt = attemptCts.Token;

                    using var req = CreateRequest(HttpMethod.Get, fileUri, config);
                    using var resp = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, attemptCt);

                    if (!resp.IsSuccessStatusCode)
                    {
                        if (IsTransientStatusCode(resp.StatusCode) && attempt < MaxRetryAttempts)
                        {
                            await DelayBeforeRetryAsync(attempt, ct);
                            continue;
                        }

                        return MapHttpError(resp.StatusCode, fileUri.ToString());
                    }

                    if (resp.Content.Headers.ContentLength is { } contentLength && contentLength > MaxDownloadBytes)
                    {
                        return WebDavOperationResult.Fail(Localization.WebDavErrorFileTooLarge);
                    }

                    try
                    {
                        long totalRead = 0;
                        var buffer = new byte[81920];
                        await using (var remoteStream = await resp.Content.ReadAsStreamAsync(attemptCt))
                        await using (var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                        {
                            int read;
                            while ((read = await remoteStream.ReadAsync(buffer, attemptCt)) > 0)
                            {
                                totalRead += read;
                                if (totalRead > MaxDownloadBytes)
                                {
                                    throw new InvalidDataException("Download size exceeds safety limit.");
                                }

                                await fileStream.WriteAsync(buffer.AsMemory(0, read), attemptCt);
                            }
                        }

                        File.Move(tempPath, localDestinationPath, overwrite: true);
                        return WebDavOperationResult.Ok("");
                    }
                    catch
                    {
                        if (File.Exists(tempPath))
                        {
                            try { File.Delete(tempPath); } catch { /* ignored */ }
                        }
                        throw;
                    }
                }
                catch (InvalidDataException)
                {
                    return WebDavOperationResult.Fail(Localization.WebDavErrorFileTooLarge);
                }
                catch (Exception ex) when (IsRetryableException(ex, ct) && attempt < MaxRetryAttempts)
                {
                    lastException = ex;
                    _logger.LogWarning(ex, "WebDAV 下载第 {Attempt} 次尝试失败，准备退避重试。", attempt);
                    await DelayBeforeRetryAsync(attempt, ct);
                }
            }

            return MapException(lastException ?? new TimeoutException("Download retries exhausted."), "DownloadFile");
        }
        catch (Exception ex)
        {
            return MapException(ex, "DownloadFile");
        }
    }

    public async Task<WebDavOperationResult> DeleteFileAsync(
        WebDavBackupConfig config,
        string remoteFileName,
        CancellationToken ct = default)
    {
        if (!TryValidateServerUri(config.ServerUrl, out var baseUri, out _, out var urlError) || baseUri == null)
        {
            return WebDavOperationResult.Fail(urlError);
        }

        try
        {
            var fileUri = BuildFileUri(baseUri, config.RemoteDirectory, remoteFileName);
            using var resp = await SendWithRetryAsync(
                () => CreateRequest(HttpMethod.Delete, fileUri, config),
                MetadataTimeout,
                HttpCompletionOption.ResponseContentRead,
                ct);
            if (resp.IsSuccessStatusCode || resp.StatusCode == HttpStatusCode.NotFound)
            {
                return WebDavOperationResult.Ok(Localization.WebDavDeleteSuccess);
            }

            return MapHttpError(resp.StatusCode, fileUri.ToString());
        }
        catch (Exception ex)
        {
            return MapException(ex, "DeleteFile");
        }
    }

    private async Task<WebDavOperationResult> EnsureDirectoryExistsAsync(Uri baseUri, WebDavBackupConfig config, CancellationToken ct)
    {
        var segments = SplitRemoteSegments(config.RemoteDirectory);
        if (segments.Length == 0)
        {
            return WebDavOperationResult.Ok("");
        }

        var current = baseUri;
        foreach (var segment in segments)
        {
            current = new Uri(current, Uri.EscapeDataString(segment) + "/");
            var checkUri = current;
            using var checkResp = await SendWithRetryAsync(
                () => CreatePropfindRequest(checkUri, config, depth: "0"),
                MetadataTimeout,
                HttpCompletionOption.ResponseContentRead,
                ct);
            if (IsPropfindSuccess(checkResp.StatusCode))
            {
                continue;
            }

            if (checkResp.StatusCode != HttpStatusCode.NotFound)
            {
                return MapHttpError(checkResp.StatusCode, current.ToString());
            }

            using var mkcolResp = await SendWithRetryAsync(
                () => CreateRequest(MkcolMethod, checkUri, config),
                MetadataTimeout,
                HttpCompletionOption.ResponseContentRead,
                ct);
            if (mkcolResp.IsSuccessStatusCode || mkcolResp.StatusCode == HttpStatusCode.MethodNotAllowed)
            {
                // 201 Created 或 405 Method Not Allowed（部分服务端在目录已存在时返回 405）均视为目录就绪
                continue;
            }

            return MapHttpError(mkcolResp.StatusCode, current.ToString());
        }

        return WebDavOperationResult.Ok("");
    }

    private async Task<HttpResponseMessage> PutFileWithRetryAsync(Uri targetUri, string localFilePath, WebDavBackupConfig config, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= MaxRetryAttempts; attempt++)
        {
            try
            {
                using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                attemptCts.CancelAfter(TransferTimeout);

                using var req = CreateRequest(HttpMethod.Put, targetUri, config);
                await using var stream = new FileStream(localFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
                using var content = new StreamContent(stream);
                content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
                req.Content = content;

                var resp = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseContentRead, attemptCts.Token);
                if (!resp.IsSuccessStatusCode && IsTransientStatusCode(resp.StatusCode) && attempt < MaxRetryAttempts)
                {
                    var code = (int)resp.StatusCode;
                    resp.Dispose();
                    _logger.LogWarning("WebDAV 上传第 {Attempt} 次收到 HTTP {StatusCode}，准备退避重试。", attempt, code);
                    await DelayBeforeRetryAsync(attempt, ct);
                    continue;
                }

                return resp;
            }
            catch (Exception ex) when (IsRetryableException(ex, ct) && attempt < MaxRetryAttempts)
            {
                _logger.LogWarning(ex, "WebDAV 上传第 {Attempt} 次尝试失败，准备退避重试。", attempt);
                await DelayBeforeRetryAsync(attempt, ct);
            }
        }

        throw new TimeoutException("WebDAV upload retries exhausted.");
    }

    private async Task<HttpResponseMessage> SendWithRetryAsync(
        Func<HttpRequestMessage> requestFactory,
        TimeSpan perAttemptTimeout,
        HttpCompletionOption completionOption,
        CancellationToken ct)
    {
        for (var attempt = 1; attempt <= MaxRetryAttempts; attempt++)
        {
            try
            {
                using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                attemptCts.CancelAfter(perAttemptTimeout);

                using var req = requestFactory();
                var resp = await _httpClient.SendAsync(req, completionOption, attemptCts.Token);
                if (!resp.IsSuccessStatusCode && IsTransientStatusCode(resp.StatusCode) && attempt < MaxRetryAttempts)
                {
                    var code = (int)resp.StatusCode;
                    resp.Dispose();
                    _logger.LogWarning("WebDAV 请求第 {Attempt} 次收到 HTTP {StatusCode}，准备退避重试。", attempt, code);
                    await DelayBeforeRetryAsync(attempt, ct);
                    continue;
                }

                return resp;
            }
            catch (Exception ex) when (IsRetryableException(ex, ct) && attempt < MaxRetryAttempts)
            {
                _logger.LogWarning(ex, "WebDAV 请求第 {Attempt} 次尝试失败，准备退避重试。", attempt);
                await DelayBeforeRetryAsync(attempt, ct);
            }
        }

        throw new TimeoutException("WebDAV request retries exhausted.");
    }

    private static bool IsTransientStatusCode(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.RequestTimeout
            or HttpStatusCode.TooManyRequests
            or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.GatewayTimeout;

    private static bool IsRetryableException(Exception ex, CancellationToken outerCt)
    {
        if (outerCt.IsCancellationRequested)
        {
            return false;
        }

        // TLS 证书错误属于确定性安全失败，绝不重试。
        if (ex is AuthenticationException || ex.InnerException is AuthenticationException)
        {
            return false;
        }

        return ex is HttpRequestException or OperationCanceledException;
    }

    private static Task DelayBeforeRetryAsync(int attempt, CancellationToken ct) =>
        Task.Delay(TimeSpan.FromSeconds(1 << (attempt - 1)), ct);

    private static HttpRequestMessage CreatePropfindRequest(Uri uri, WebDavBackupConfig config, string depth)
    {
        var req = CreateRequest(PropfindMethod, uri, config);
        req.Headers.Add("Depth", depth);
        req.Content = new StringContent(PropfindBody, Encoding.UTF8, "application/xml");
        return req;
    }

    private async Task TryDeleteSilentAsync(Uri uri, WebDavBackupConfig config)
    {
        try
        {
            using var cts = new CancellationTokenSource(CleanupTimeout);
            using var req = CreateRequest(HttpMethod.Delete, uri, config);
            using var _ = await _httpClient.SendAsync(req, cts.Token);
        }
        catch
        {
            // 忽略临时文件清理失败
        }
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, Uri uri, WebDavBackupConfig config)
    {
        var req = new HttpRequestMessage(method, uri);
        if (!string.IsNullOrEmpty(config.Username) || !string.IsNullOrEmpty(config.Password))
        {
            var token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{config.Username}:{config.Password}"));
            req.Headers.Authorization = new AuthenticationHeaderValue("Basic", token);
        }
        return req;
    }

    private static Uri BuildDirectoryUri(Uri baseUri, string? remoteDirectory)
    {
        var current = baseUri;
        foreach (var seg in SplitRemoteSegments(remoteDirectory))
        {
            current = new Uri(current, Uri.EscapeDataString(seg) + "/");
        }
        return current;
    }

    private static Uri BuildFileUri(Uri baseUri, string? remoteDirectory, string fileName)
    {
        var dirUri = BuildDirectoryUri(baseUri, remoteDirectory);
        return new Uri(dirUri, Uri.EscapeDataString(fileName));
    }

    private static string[] SplitRemoteSegments(string? remoteDirectory)
    {
        if (string.IsNullOrWhiteSpace(remoteDirectory))
        {
            return [];
        }

        return remoteDirectory
            .Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(seg => seg != "." && seg != "..")
            .ToArray();
    }

    private static List<WebDavRemoteBackupItem> ParsePropfindResponse(string xmlText, Uri directoryUri)
    {
        var results = new List<WebDavRemoteBackupItem>();
        if (string.IsNullOrWhiteSpace(xmlText))
        {
            return results;
        }

        var doc = XDocument.Parse(xmlText);
        var normalizedDirPath = Uri.UnescapeDataString(directoryUri.AbsolutePath).TrimEnd('/');

        foreach (var response in doc.Descendants().Where(e => e.Name.LocalName.Equals("response", StringComparison.OrdinalIgnoreCase)))
        {
            var hrefRaw = response.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("href", StringComparison.OrdinalIgnoreCase))?.Value;
            if (string.IsNullOrWhiteSpace(hrefRaw))
            {
                continue;
            }

            var hrefPath = ExtractPath(hrefRaw).TrimEnd('/');
            if (string.Equals(hrefPath, normalizedDirPath, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var isCollection = response.Descendants()
                .Any(e => e.Name.LocalName.Equals("collection", StringComparison.OrdinalIgnoreCase));
            if (isCollection)
            {
                continue;
            }

            var fileName = Path.GetFileName(hrefPath);
            if (string.IsNullOrWhiteSpace(fileName) || !fileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var lengthText = response.Descendants()
                .FirstOrDefault(e => e.Name.LocalName.Equals("getcontentlength", StringComparison.OrdinalIgnoreCase))?.Value;
            var sizeBytes = long.TryParse(lengthText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedLen)
                ? parsedLen
                : -1L;

            var modifiedText = response.Descendants()
                .FirstOrDefault(e => e.Name.LocalName.Equals("getlastmodified", StringComparison.OrdinalIgnoreCase))?.Value;
            DateTimeOffset? lastModified = DateTimeOffset.TryParse(modifiedText, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsedMod)
                ? parsedMod
                : null;

            results.Add(new WebDavRemoteBackupItem
            {
                FileName = fileName,
                SizeBytes = sizeBytes,
                LastModified = lastModified
            });
        }

        return results;
    }

    private static string ExtractPath(string href)
    {
        if (Uri.TryCreate(href, UriKind.Absolute, out var abs))
        {
            return Uri.UnescapeDataString(abs.AbsolutePath);
        }

        var clean = href;
        var q = clean.IndexOf('?');
        if (q >= 0)
        {
            clean = clean[..q];
        }
        return Uri.UnescapeDataString(clean);
    }

    private static bool IsPropfindSuccess(HttpStatusCode code) =>
        code == HttpStatusCode.MultiStatus || ((int)code >= 200 && (int)code < 300);

    private static bool IsPrivateOrLoopbackHost(string host)
    {
        if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".local", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!IPAddress.TryParse(host, out var ip))
        {
            return false;
        }

        if (IPAddress.IsLoopback(ip))
        {
            return true;
        }

        if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
        {
            var b = ip.GetAddressBytes();
            return b[0] == 10 ||
                   (b[0] == 172 && b[1] >= 16 && b[1] <= 31) ||
                   (b[0] == 192 && b[1] == 168) ||
                   (b[0] == 169 && b[1] == 254);
        }

        if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
        {
            var b = ip.GetAddressBytes();
            return (b[0] & 0xFE) == 0xFC || ip.IsIPv6LinkLocal;
        }

        return false;
    }

    private WebDavOperationResult MapHttpError(HttpStatusCode statusCode, string endpoint)
    {
        var code = (int)statusCode;
        var message = statusCode switch
        {
            HttpStatusCode.Unauthorized => Localization.WebDavErrorUnauthorized,
            HttpStatusCode.Forbidden => Localization.WebDavErrorForbidden,
            HttpStatusCode.NotFound => Localization.WebDavErrorNotFound,
            HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotImplemented => Localization.WebDavErrorNotWebDav,
            HttpStatusCode.InsufficientStorage => Localization.WebDavErrorInsufficientStorage,
            HttpStatusCode.TooManyRequests => Localization.WebDavErrorRateLimited,
            HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.RedirectKeepVerb or HttpStatusCode.PermanentRedirect =>
                Localization.WebDavErrorRedirected,
            _ => string.Format(Localization.WebDavErrorHttpStatusFmt, code)
        };
        _logger.LogWarning("WebDAV 请求失败：HTTP {StatusCode} ({Endpoint})", code, endpoint);
        return WebDavOperationResult.Fail(message, $"HTTP {code} ({endpoint})");
    }

    private WebDavOperationResult MapException(Exception ex, string operation)
    {
        _logger.LogWarning(ex, "WebDAV {Operation} 失败。", operation);
        if (ex is OperationCanceledException or TimeoutException)
        {
            return WebDavOperationResult.Fail(Localization.WebDavErrorTimeout, ex.Message);
        }

        if (ex is AuthenticationException || ex.InnerException is AuthenticationException)
        {
            return WebDavOperationResult.Fail(Localization.WebDavErrorTlsFailed, ex.Message);
        }

        return WebDavOperationResult.Fail(Localization.WebDavErrorNetwork, ex.Message);
    }

    private static string SanitizeUserAgentVersion(string version)
    {
        var sb = new StringBuilder(version.Length);
        foreach (var ch in version)
        {
            if (char.IsAsciiLetterOrDigit(ch) || ch is '.' or '-' or '_')
            {
                sb.Append(ch);
            }
        }
        return sb.Length > 0 ? sb.ToString() : "2.0";
    }
}
