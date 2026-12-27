using System.Net.Sockets;

namespace ClassIsland.Suite.Protocol.Transport;

public sealed class UnixSocketSuiteServerTransport : ISuiteServerTransport
{
    private readonly Socket _listener;
    private readonly string _socketPath;
    private int _disposed;

    public string EndpointName => _socketPath;
    public bool HostHasUIAccess => false;

    public UnixSocketSuiteServerTransport(string? socketPath = null)
    {
        _socketPath = socketPath ?? SuiteProtocolConstants.GetUnixSocketPath();
        var dir = Path.GetDirectoryName(_socketPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        if (File.Exists(_socketPath))
        {
            File.Delete(_socketPath);
        }

        _listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        _listener.Bind(new UnixDomainSocketEndPoint(_socketPath));

        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(_socketPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        _listener.Listen(32);
    }

    public async Task<SuiteAcceptedConnection> AcceptAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        var clientSocket = await _listener.AcceptAsync(cancellationToken).ConfigureAwait(false);
        var stream = new NetworkStream(clientSocket, ownsSocket: true);
        var identity = new SuitePeerIdentity(
            ProcessId: 0,
            UserSid: SuiteProtocolConstants.ResolveCurrentUserSid(),
            ExecutablePath: null,
            HasUIAccess: false,
            IsElevated: false);
        return new SuiteAcceptedConnection(stream, identity);
    }

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return ValueTask.CompletedTask;
        }

        try
        {
            _listener.Dispose();
        }
        catch
        {
            // 忽略监听套接字关闭异常。
        }

        try
        {
            if (File.Exists(_socketPath))
            {
                File.Delete(_socketPath);
            }
        }
        catch
        {
            // 忽略套接字文件清理异常。
        }

        return ValueTask.CompletedTask;
    }
}

public sealed class UnixSocketSuiteClientTransport : ISuiteClientTransport
{
    public string EndpointName { get; }

    public UnixSocketSuiteClientTransport(string? socketPath = null)
    {
        EndpointName = socketPath ?? SuiteProtocolConstants.GetUnixSocketPath();
    }

    public async Task<Stream> ConnectAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (timeout > TimeSpan.Zero && timeout != Timeout.InfiniteTimeSpan)
        {
            cts.CancelAfter(timeout);
        }

        try
        {
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(EndpointName), cts.Token).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
