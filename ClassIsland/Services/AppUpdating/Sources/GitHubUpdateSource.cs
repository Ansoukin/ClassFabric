using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using ClassIsland.Assets.Localization.Services.Update;
using ClassIsland.Models.Update;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Services.AppUpdating.Sources;

/// <summary>
/// 从 GitHub Releases 获取应用更新的更新源。GitCode 的 v5 接口与本类面对的 GitHub 接口同构，
/// 因此 GitCode 更新源直接派生自本类，只覆写宿主相关的差异点。
/// </summary>
internal class GitHubUpdateSource : IUpdateSource, IDisposable
{
    /// <summary>
    /// 正式版通道 ID。
    /// </summary>
    public const string StableChannelId = "stable";

    /// <summary>
    /// RC 候选版通道 ID。
    /// </summary>
    public const string RcChannelId = "rc";

    /// <summary>
    /// Beta 测试版通道 ID。
    /// </summary>
    public const string BetaChannelId = "beta";

    /// <summary>
    /// Alpha 开发预览版通道 ID。
    /// </summary>
    public const string AlphaChannelId = "alpha";

    /// <summary>
    /// 历史预览版通道 ID（兼容旧设置，等同于 <see cref="AlphaChannelId"/>）。
    /// </summary>
    public const string PreviewChannelId = "preview";

    /// <summary>
    /// 正式版通道在设置中的持久化 GUID。该值固定，用于兼容既有的更新通道下拉框绑定。
    /// </summary>
    public static readonly Guid StableChannelGuid = new("6d1f5c2e-2f6b-4c8e-9d31-2a7f4b0c5e11");

    /// <summary>
    /// 历史预览版通道（现映射为 Alpha 开发预览版）在设置中的持久化 GUID。
    /// </summary>
    public static readonly Guid PreviewChannelGuid = new("6d1f5c2e-2f6b-4c8e-9d31-2a7f4b0c5e12");

    /// <summary>
    /// Beta 测试版通道在设置中的持久化 GUID。
    /// </summary>
    public static readonly Guid BetaChannelGuid = new("6d1f5c2e-2f6b-4c8e-9d31-2a7f4b0c5e13");

    /// <summary>
    /// RC 候选版通道在设置中的持久化 GUID。
    /// </summary>
    public static readonly Guid RcChannelGuid = new("6d1f5c2e-2f6b-4c8e-9d31-2a7f4b0c5e14");

    /// <summary>
    /// Alpha 开发预览版通道 GUID（沿用 <see cref="PreviewChannelGuid"/>，老预览通道用户无缝衔接）。
    /// </summary>
    public static Guid AlphaChannelGuid => PreviewChannelGuid;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly TimeSpan CacheFreshness = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan RateLimitBackoff = TimeSpan.FromMinutes(10);

    private DateTimeOffset _rateLimitedUntil = DateTimeOffset.MinValue;

    /// <summary>
    /// 初始化一个 GitHub Releases 更新源。
    /// </summary>
    /// <param name="repository">形如 <c>owner/repo</c> 的仓库名。</param>
    /// <param name="cacheDirectory">本地缓存目录。为空时不启用缓存。</param>
    /// <param name="handler">可注入的 HTTP 消息处理器，用于离线测试。</param>
    /// <param name="logger">日志记录器。</param>
    public GitHubUpdateSource(string repository, string? cacheDirectory = null,
        HttpMessageHandler? handler = null, ILogger? logger = null)
    {
        var normalized = (repository ?? string.Empty).Trim().Trim('/');
        Repository = string.IsNullOrWhiteSpace(normalized)
            ? UpdateSourceIds.DefaultGitHubRepository
            : normalized;
        _cacheDirectory = string.IsNullOrWhiteSpace(cacheDirectory) ? null : cacheDirectory;
        Logger = logger;
        _httpClient = handler == null ? new HttpClient() : new HttpClient(handler, false);
        _httpClient.BaseAddress = new Uri(ApiBaseUrl);
        _httpClient.Timeout = TimeSpan.FromSeconds(30);
        _httpClient.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("ClassFabric", "1.0"));
        if (!string.IsNullOrWhiteSpace(AcceptHeader))
        {
            _httpClient.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue(AcceptHeader));
        }
    }

    /// <summary>
    /// 当前使用的 GitHub 仓库。
    /// </summary>
    public string Repository { get; }

    /// <summary>
    /// 当前使用的缓存目录，未启用缓存时为 <c>null</c>。
    /// </summary>
    private readonly string? _cacheDirectory;

    private readonly HttpClient _httpClient;

    private ILogger? Logger { get; }

    /// <inheritdoc />
    public virtual UpdateSourceKind Kind => UpdateSourceKind.GitHub;

    /// <inheritdoc />
    public virtual string DisplayName => "GitHub Releases";

    /// <summary>
    /// 错误与日志文案中用来称呼宿主的名称。
    /// </summary>
    protected virtual string HostLabel => "GitHub";

    /// <summary>
    /// Releases 接口的根地址，以斜杠结尾。
    /// </summary>
    protected virtual string ApiBaseUrl => "https://api.github.com/";

    /// <summary>
    /// 请求 Releases 接口时携带的 Accept 头；宿主不需要时返回 <c>null</c>。
    /// </summary>
    protected virtual string? AcceptHeader => "application/vnd.github+json";

    /// <summary>
    /// 本地缓存文件名前缀。同一仓库名在不同宿主上不能共用缓存。
    /// </summary>
    protected virtual string CacheFilePrefix => "GitHubReleases";

    /// <summary>
    /// 限流提示中关于匿名访问配额的说明；宿主没有对应配额时返回空串。
    /// </summary>
    protected virtual string AnonymousRateLimitHint => Localization.GitHubAnonymousRateLimitHint;

    /// <summary>
    /// 将持久化的通道 GUID 转换为更新源通道 ID。
    /// </summary>
    public static string GetChannelIdFromGuid(Guid channelGuid)
    {
        if (channelGuid == RcChannelGuid) return RcChannelId;
        if (channelGuid == BetaChannelGuid) return BetaChannelId;
        if (channelGuid == AlphaChannelGuid) return AlphaChannelId;
        return StableChannelId;
    }

    /// <summary>
    /// 将更新源通道 ID 转换为持久化的通道 GUID。
    /// </summary>
    public static Guid GetChannelGuid(string? channelId)
    {
        if (string.Equals(channelId, RcChannelId, StringComparison.OrdinalIgnoreCase))
            return RcChannelGuid;
        if (string.Equals(channelId, BetaChannelId, StringComparison.OrdinalIgnoreCase))
            return BetaChannelGuid;
        if (string.Equals(channelId, AlphaChannelId, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(channelId, PreviewChannelId, StringComparison.OrdinalIgnoreCase))
            return AlphaChannelGuid;
        return StableChannelGuid;
    }

    /// <summary>
    /// 判断某个持久化通道 GUID 是否属于 GitHub / GitCode 更新源。
    /// </summary>
    public static bool IsGitHubChannelGuid(Guid channelGuid) =>
        channelGuid == StableChannelGuid ||
        channelGuid == RcChannelGuid ||
        channelGuid == BetaChannelGuid ||
        channelGuid == AlphaChannelGuid;

    /// <summary>
    /// 按当前安装形态计算 GitHub Release 中应当存在的更新包文件名。
    /// </summary>
    /// <param name="packagingType">安装形态。</param>
    /// <param name="subChannel">子频道。</param>
    /// <returns>期望的资产名；当前安装形态不支持时返回 <c>null</c>。</returns>
    public static string? GetExpectedAssetName(string packagingType, string subChannel) => packagingType switch
    {
        "installer" => $"ClassFabric_{subChannel}.exe",
        "folder" or "folderClassic" => $"ClassFabric_app_{subChannel}.zip",
        _ => null
    };

    /// <summary>
    /// 构造本更新源的通道列表。通道 ID 使用固定的 GUID，与 <c>DistributionMetadata.Channels</c> 的键类型一致。
    /// 该操作不需要网络请求。文案中的宿主名取自 <see cref="HostLabel"/>，GitCode 更新源继承本方法后自动显示自己的名称。
    /// </summary>
    public virtual UpdateSourceChannels CreateChannels() => new(
    [
        new(StableChannelGuid.ToString(), Localization.ChannelStableName, string.Format(Localization.ChannelStableDescFmt, HostLabel)),
        new(RcChannelGuid.ToString(), Localization.ChannelRcName, string.Format(Localization.ChannelRcDescFmt, HostLabel)),
        new(BetaChannelGuid.ToString(), Localization.ChannelBetaName, string.Format(Localization.ChannelBetaDescFmt, HostLabel)),
        new(AlphaChannelGuid.ToString(), Localization.ChannelAlphaName, string.Format(Localization.ChannelAlphaDescFmt, HostLabel))
    ], StableChannelGuid.ToString());

    /// <inheritdoc />
    public virtual Task<UpdateSourceChannels> GetChannelsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(CreateChannels());

    /// <inheritdoc />
    public async Task<UpdateRelease?> GetLatestReleaseAsync(
        UpdateSourceRequest request,
        CancellationToken cancellationToken = default)
    {
        var minStage = GetMinimumStage(request.ChannelId);
        var releases = await GetReleasesAsync(request.ForceRefresh, cancellationToken);

        var candidate = releases
            .Where(x => !x.Draft && !string.IsNullOrWhiteSpace(x.TagName))
            .Select(x => (Release: x, Version: ParseVersion(x.TagName)))
            .Where(x => x.Version.HasValue)
            .Where(x => GetEffectiveStage(x.Release, x.Version!.Value) >= minStage)
            .OrderByDescending(x => x.Version!.Value)
            .ThenByDescending(x => x.Release.EffectivePublishedAt ?? DateTimeOffset.MinValue)
            .FirstOrDefault();

        if (candidate.Release == null)
        {
            return null;
        }

        var expectedAssetName = GetExpectedAssetName(request.PackagingType, request.SubChannel);
        var asset = expectedAssetName == null
            ? null
            : candidate.Release.Assets.FirstOrDefault(x =>
                string.Equals(x.Name, expectedAssetName, StringComparison.OrdinalIgnoreCase));

        if (asset == null)
        {
            Logger?.LogWarning(
                "{HostLabel} 更新源命中版本 {Tag}，但没有与当前安装形态匹配的更新包（期望 {Asset}）。",
                HostLabel, candidate.Release.TagName, expectedAssetName ?? "当前安装形态无对应资产");
        }
        else
        {
            Logger?.LogInformation("{HostLabel} 更新源命中版本 {Tag}，更新包 {Asset}", HostLabel, candidate.Release.TagName, asset.Name);
        }

        IReadOnlyList<UpdatePackageAsset> assets = [];
        if (asset != null)
        {
            assets = [new UpdatePackageAsset(asset.Name, asset.DownloadUri, asset.Size)];
        }

        var normalizedVersion = candidate.Version!.Value.NormalizedString;
        return new UpdateRelease(
            normalizedVersion,
            NormalizeTag(candidate.Release.TagName),
            candidate.Release.Body ?? string.Empty,
            candidate.Release.EffectivePublishedAt,
            assets,
            NativeMetadata: candidate.Release);
    }

    private static ReleaseStage GetMinimumStage(string? channelId)
    {
        if (Guid.TryParse(channelId, out var guid))
        {
            if (guid == RcChannelGuid) return ReleaseStage.Rc;
            if (guid == BetaChannelGuid) return ReleaseStage.Beta;
            if (guid == AlphaChannelGuid) return ReleaseStage.Alpha;
            return ReleaseStage.Stable;
        }

        if (string.Equals(channelId, RcChannelId, StringComparison.OrdinalIgnoreCase))
            return ReleaseStage.Rc;
        if (string.Equals(channelId, BetaChannelId, StringComparison.OrdinalIgnoreCase))
            return ReleaseStage.Beta;
        if (string.Equals(channelId, AlphaChannelId, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(channelId, PreviewChannelId, StringComparison.OrdinalIgnoreCase))
            return ReleaseStage.Alpha;
        return ReleaseStage.Stable;
    }

    /// <summary>
    /// 综合 Release 的 Prerelease 标志与版本后缀判定有效发布阶段：
    /// 只要 tag 带预发布后缀或 Release 标了 Prerelease，就不允许流入正式版通道；
    /// 历史上无后缀但标了 Prerelease 的旧版归入 Beta，兼容旧有测试版序列。
    /// </summary>
    private static ReleaseStage GetEffectiveStage(GitHubRelease release, AppVersionNumber version)
    {
        if (version.IsPrerelease)
        {
            return version.Stage;
        }

        return release.Prerelease ? ReleaseStage.Beta : ReleaseStage.Stable;
    }

    private static string NormalizeTag(string tagName) => tagName.Trim().TrimStart('v', 'V');

    private static AppVersionNumber? ParseVersion(string tagName) =>
        AppVersionNumber.TryParse(tagName, out var version) ? version : null;

    /// <summary>
    /// 从远端 Releases 获取历史更新日志列表（复用 10 分钟缓存与 ETag；网络不可用时优先回退本地磁盘缓存）。
    /// </summary>
    public async Task<IReadOnlyList<ChangelogVersionInfo>> GetReleaseHistoryAsync(
        bool forceRefresh = false,
        CancellationToken cancellationToken = default)
    {
        var releases = await GetReleasesAsync(forceRefresh, cancellationToken, fallbackToCacheOnNetworkError: true);
        return releases
            .Where(x => !x.Draft && !string.IsNullOrWhiteSpace(x.TagName))
            .Select(x => (Release: x, Version: ParseVersion(x.TagName)))
            .OrderByDescending(x => x.Version.HasValue)
            .ThenByDescending(x => x.Version ?? AppVersionNumber.Zero)
            .ThenByDescending(x => x.Release.EffectivePublishedAt ?? DateTimeOffset.MinValue)
            .Select(x =>
            {
                var rawTag = x.Release.TagName.Trim();
                var normalized = NormalizeTag(rawTag);
                var releaseName = x.Release.Name?.Trim() ?? "";
                var displayTag = !string.IsNullOrWhiteSpace(releaseName)
                                 && !string.Equals(releaseName, rawTag, StringComparison.OrdinalIgnoreCase)
                                 && !string.Equals(releaseName, normalized, StringComparison.OrdinalIgnoreCase)
                    ? releaseName
                    : "";
                return new ChangelogVersionInfo
                {
                    Version = normalized,
                    Tag = displayTag,
                    Date = x.Release.EffectivePublishedAt?.ToLocalTime().ToString("yyyy-MM-dd") ?? "",
                    File = rawTag,
                    ReleaseTag = rawTag,
                    Author = x.Release.Author?.Login?.Trim() ?? "",
                    Body = x.Release.Body ?? ""
                };
            })
            .ToList();
    }

    private async Task<GitHubRelease[]> GetReleasesAsync(
        bool forceRefresh,
        CancellationToken cancellationToken,
        bool fallbackToCacheOnNetworkError = false)
    {
        var cachedJson = await ReadCacheAsync(cancellationToken);
        if (!forceRefresh && cachedJson != null && !IsCacheExpired())
        {
            return DeserializeReleases(cachedJson);
        }

        if (DateTimeOffset.UtcNow < _rateLimitedUntil)
        {
            if (!forceRefresh && cachedJson != null)
            {
                Logger?.LogWarning("{HostLabel} 接口处于限流退避期，改用本地缓存的发行信息。", HostLabel);
                return DeserializeReleases(cachedJson);
            }

            throw new InvalidOperationException(
                string.Format(Localization.UpdateSourceRateLimitBackoffFmt, HostLabel, Repository, _rateLimitedUntil.ToLocalTime().ToString("HH:mm")));
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, $"repos/{Repository}/releases?per_page=20");
        var etag = await ReadEtagAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(etag))
        {
            request.Headers.TryAddWithoutValidation("If-None-Match", etag);
        }

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger?.LogWarning(ex, "获取 {HostLabel} 发行信息失败。", HostLabel);
            if (fallbackToCacheOnNetworkError && cachedJson != null)
            {
                Logger?.LogInformation("{HostLabel} 网络不可用，已回退本地缓存的发行日志。", HostLabel);
                return DeserializeReleases(cachedJson);
            }
            throw new InvalidOperationException(string.Format(Localization.UpdateSourceConnectFailedFmt, HostLabel), ex);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.NotModified && cachedJson != null)
            {
                TouchCache();
                return DeserializeReleases(cachedJson);
            }

            if (IsRateLimited(response.StatusCode))
            {
                _rateLimitedUntil = DateTimeOffset.UtcNow + RateLimitBackoff;
                var message = BuildRateLimitMessage(response);
                if (cachedJson != null)
                {
                    Logger?.LogWarning("{Message} 已改用本地缓存的发行信息。", message);
                    return DeserializeReleases(cachedJson);
                }

                throw new InvalidOperationException(message);
            }

            if (!response.IsSuccessStatusCode)
            {
                var message = response.StatusCode == HttpStatusCode.NotFound
                    ? string.Format(Localization.UpdateSourceRepoNotFoundFmt, HostLabel, Repository)
                    : string.Format(Localization.UpdateSourceUnexpectedHttpFmt, HostLabel, (int)response.StatusCode, response.ReasonPhrase);
                if (fallbackToCacheOnNetworkError && cachedJson != null)
                {
                    Logger?.LogWarning("{Message} 已回退本地缓存的发行日志。", message);
                    return DeserializeReleases(cachedJson);
                }
                throw new InvalidOperationException(message);
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var releases = DeserializeReleases(json);
            await WriteCacheAsync(json, response.Headers.ETag?.Tag, cancellationToken);
            return releases;
        }
    }

    private static bool IsRateLimited(HttpStatusCode statusCode) =>
        statusCode == HttpStatusCode.Forbidden || (int)statusCode == 429;

    private string BuildRateLimitMessage(HttpResponseMessage response)
    {
        var reason = (int)response.StatusCode == 429
            ? string.Format(Localization.UpdateSourceRateLimit429Fmt, HostLabel)
            : string.Format(Localization.UpdateSourceRateLimit403Fmt, HostLabel);
        var remaining = response.Headers.TryGetValues("X-RateLimit-Remaining", out var values)
            ? values.FirstOrDefault()
            : null;
        var hint = remaining == "0" ? AnonymousRateLimitHint : "";
        var retryAfter = response.Headers.RetryAfter?.Delta;
        var retry = retryAfter is { TotalSeconds: > 0 }
            ? string.Format(Localization.UpdateSourceRetryAfterMinutesFmt, Math.Max(1, Math.Ceiling(retryAfter.Value.TotalMinutes)))
            : Localization.UpdateSourceRetryLaterSuffix;
        return string.Format(Localization.UpdateSourceRateLimitSummaryFmt, reason, hint, Repository, retry);
    }

    private GitHubRelease[] DeserializeReleases(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<GitHubRelease[]>(json, JsonOptions) ?? [];
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(string.Format(Localization.UpdateSourceParseFailedFmt, HostLabel, ex.Message), ex);
        }
    }

    private string? CacheFilePath => _cacheDirectory == null
        ? null
        : Path.Combine(_cacheDirectory, $"{CacheFilePrefix}.{SanitizeRepository(Repository)}.json");

    private string? CacheEtagFilePath => CacheFilePath == null ? null : CacheFilePath + ".etag";

    private static string SanitizeRepository(string repository) =>
        new(repository.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_').ToArray());

    private bool IsCacheExpired()
    {
        var path = CacheFilePath;
        return path == null || !File.Exists(path) ||
               DateTimeOffset.UtcNow - File.GetLastWriteTimeUtc(path) > CacheFreshness;
    }

    private async Task<string?> ReadCacheAsync(CancellationToken cancellationToken)
    {
        var path = CacheFilePath;
        if (path == null || !File.Exists(path))
        {
            return null;
        }

        try
        {
            return await File.ReadAllTextAsync(path, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger?.LogWarning(ex, "读取 {HostLabel} 更新缓存失败。", HostLabel);
            return null;
        }
    }

    private async Task<string?> ReadEtagAsync(CancellationToken cancellationToken)
    {
        var path = CacheEtagFilePath;
        if (path == null || !File.Exists(path))
        {
            return null;
        }

        try
        {
            return await File.ReadAllTextAsync(path, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger?.LogWarning(ex, "读取 {HostLabel} 更新缓存标记失败。", HostLabel);
            return null;
        }
    }

    private async Task WriteCacheAsync(string json, string? etag, CancellationToken cancellationToken)
    {
        var path = CacheFilePath;
        if (path == null || _cacheDirectory == null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(_cacheDirectory);
            await File.WriteAllTextAsync(path, json, Encoding.UTF8, cancellationToken);
            if (!string.IsNullOrWhiteSpace(etag))
            {
                await File.WriteAllTextAsync(CacheEtagFilePath!, etag, Encoding.UTF8, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            Logger?.LogWarning(ex, "写入 {HostLabel} 更新缓存失败。", HostLabel);
        }
    }

    private void TouchCache()
    {
        var path = CacheFilePath;
        if (path == null || !File.Exists(path))
        {
            return;
        }

        try
        {
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            Logger?.LogWarning(ex, "更新 {HostLabel} 缓存时间戳失败。", HostLabel);
        }
    }

    /// <inheritdoc />
    public void Dispose() => _httpClient.Dispose();

    private sealed record GitHubRelease(
        [property: JsonPropertyName("tag_name")] string TagName,
        [property: JsonPropertyName("name")] string? Name,
        string? Body,
        bool Draft,
        bool Prerelease,
        [property: JsonPropertyName("published_at")] DateTimeOffset? PublishedAt,
        [property: JsonPropertyName("created_at")] DateTimeOffset? CreatedAt,
        [property: JsonPropertyName("author")] GitHubReleaseAuthor? Author,
        GitHubAsset[] Assets)
    {
        public DateTimeOffset? EffectivePublishedAt => PublishedAt ?? CreatedAt;
    }

    private sealed record GitHubReleaseAuthor(string? Login);

    private sealed record GitHubAsset(
        string Name,
        long Size,
        [property: JsonPropertyName("browser_download_url")] Uri DownloadUri);
}