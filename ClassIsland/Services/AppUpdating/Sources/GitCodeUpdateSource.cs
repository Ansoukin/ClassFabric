using System.Net.Http;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Services.AppUpdating.Sources;

/// <summary>
/// 从 GitCode Releases 获取应用更新的更新源。GitCode v5 接口沿用 GitHub Releases 的请求路径与响应结构，
/// 发行版时间使用 <c>created_at</c>（不含 <c>published_at</c> 与 <c>draft</c>），共用的解析逻辑会回退到 <c>created_at</c>。
/// </summary>
internal sealed class GitCodeUpdateSource : GitHubUpdateSource
{
    /// <summary>
    /// 初始化一个 GitCode Releases 更新源。
    /// </summary>
    /// <param name="cacheDirectory">本地缓存目录。为空时不启用缓存。</param>
    /// <param name="handler">可注入的 HTTP 消息处理器，用于离线测试。</param>
    /// <param name="logger">日志记录器。</param>
    public GitCodeUpdateSource(string? cacheDirectory = null,
        HttpMessageHandler? handler = null, ILogger? logger = null)
        : base(UpdateSourceIds.DefaultGitCodeRepository, cacheDirectory, handler, logger)
    {
    }

    /// <inheritdoc />
    public override UpdateSourceKind Kind => UpdateSourceKind.GitCode;

    /// <inheritdoc />
    public override string DisplayName => "GitCode Releases";

    /// <inheritdoc />
    protected override string HostLabel => "GitCode";

    /// <inheritdoc />
    protected override string ApiBaseUrl => "https://api.gitcode.com/api/v5/";

    /// <inheritdoc />
    // GitCode 接口不认 GitHub 专属的版本化 Accept 头，不发。
    protected override string? AcceptHeader => null;

    /// <inheritdoc />
    protected override string CacheFilePrefix => "GitCodeReleases";

    /// <inheritdoc />
    // GitCode 没有公开的匿名访问配额数字，限流提示里不写死。
    protected override string AnonymousRateLimitHint => "";
}
