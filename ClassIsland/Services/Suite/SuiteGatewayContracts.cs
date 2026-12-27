using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ClassIsland.Suite.Protocol;
using ClassIsland.Suite.Protocol.Rpc;
using ClassIsland.Suite.Protocol.Transport;

namespace ClassIsland.Services.Suite;

public sealed record SuiteGatewayContext(
    SuiteJsonRpcConnection Connection,
    SuitePeerIdentity Identity,
    SuiteConnectionRole Role,
    string PeerAppId,
    string Method,
    CancellationToken CancellationToken);

public delegate ValueTask<JsonElement?> SuiteGatewayHandler(
    SuiteGatewayContext context,
    JsonElement? parameters);

public sealed record SuiteGatewayRoute(
    string Method,
    SuiteGatewayTier RequiredTier,
    SuiteGatewayHandler Handler,
    int RateLimitPerMinute = 0);

public interface ISuiteGatewayModule
{
    IEnumerable<SuiteGatewayRoute> GetRoutes();
}

/// <summary>
/// 滑动时间窗频控器，防止外部套件短时间刷屏打爆提醒队列或语音引擎。
/// </summary>
public sealed class SuiteGatewayRateLimiter
{
    private readonly ConcurrentDictionary<string, Queue<long>> _windows = new(StringComparer.Ordinal);

    public bool TryAcquire(string bucketKey, int limitPerMinute)
    {
        if (limitPerMinute <= 0)
        {
            return true;
        }

        var now = DateTimeOffset.UtcNow.Ticks;
        var cutoff = now - TimeSpan.FromMinutes(1).Ticks;
        var queue = _windows.GetOrAdd(bucketKey, static _ => new Queue<long>());

        lock (queue)
        {
            while (queue.Count > 0 && queue.Peek() < cutoff)
            {
                queue.Dequeue();
            }

            if (queue.Count >= limitPerMinute)
            {
                return false;
            }

            queue.Enqueue(now);
            return true;
        }
    }
}

/// <summary>
/// 统一宿主能力网关路由器，强制执行权限分级拦截（Default-Deny）与频控中间件。
/// </summary>
public sealed class SuiteGatewayRouter
{
    private readonly Dictionary<string, SuiteGatewayRoute> _routes = new(StringComparer.Ordinal);
    private readonly SuiteGatewayRateLimiter _rateLimiter = new();

    public void RegisterModule(ISuiteGatewayModule module)
    {
        foreach (var route in module.GetRoutes())
        {
            _routes[route.Method] = route;
        }
    }

    public bool CanHandle(string method) => _routes.ContainsKey(method);

    public async ValueTask<JsonElement?> DispatchAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        if (!_routes.TryGetValue(context.Method, out var route))
        {
            throw new SuiteRpcException(SuiteErrorCodes.MethodNotFound, $"未找到网关方法 '{context.Method}'。");
        }

        // 铁律：Tier 2 写方法严格要求独立令牌授权的 AuthorizedWriter 角色，普通伴生通道默认拒绝。
        if (route.RequiredTier == SuiteGatewayTier.AuthorizedWriter &&
            context.Role != SuiteConnectionRole.AuthorizedWriter)
        {
            throw new SuiteRpcException(
                SuiteErrorCodes.UnauthorizedPeer,
                $"当前连接角色 '{context.Role}' 无权调用受保护写方法 '{context.Method}'。");
        }

        if (route.RateLimitPerMinute > 0)
        {
            var bucketKey = $"{context.PeerAppId}:{context.Method}";
            if (!_rateLimiter.TryAcquire(bucketKey, route.RateLimitPerMinute))
            {
                throw new SuiteRpcException(
                    SuiteErrorCodes.RateLimited,
                    $"方法 '{context.Method}' 调用过于频繁，请稍后重试。");
            }
        }

        return await route.Handler(context, parameters).ConfigureAwait(false);
    }
}
