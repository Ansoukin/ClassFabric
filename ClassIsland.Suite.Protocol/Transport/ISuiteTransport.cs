namespace ClassIsland.Suite.Protocol.Transport;

/// <summary>
/// 经操作系统内核核验的已连接对端进程身份。
/// </summary>
public sealed record SuitePeerIdentity(
    int ProcessId,
    string UserSid,
    string? ExecutablePath,
    bool HasUIAccess,
    bool IsElevated);

public sealed record SuiteAcceptedConnection(
    Stream Stream,
    SuitePeerIdentity Identity);

public interface ISuiteServerTransport : IAsyncDisposable
{
    string EndpointName { get; }
    bool HostHasUIAccess { get; }

    /// <summary>
    /// 等待并接收下一个通过同用户鉴权的本地连接。
    /// </summary>
    Task<SuiteAcceptedConnection> AcceptAsync(CancellationToken cancellationToken);
}

public interface ISuiteClientTransport
{
    string EndpointName { get; }

    /// <summary>
    /// 在指定超时内连接本地套件总线服务端。
    /// </summary>
    Task<Stream> ConnectAsync(TimeSpan timeout, CancellationToken cancellationToken);
}
