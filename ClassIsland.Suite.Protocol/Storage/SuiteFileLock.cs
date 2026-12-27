using System.Diagnostics;

namespace ClassIsland.Suite.Protocol.Storage;

/// <summary>
/// 跨进程内核级排他锁文件（<c>.suite-config.lock</c>）。
/// 规避 Windows 命名 Mutex 的线程亲和性（原生兼容 async/await）与 AbandonedMutexException，
/// 进程异常崩溃时由操作系统内核即时回收句柄。
/// </summary>
public sealed class SuiteFileLock : IAsyncDisposable, IDisposable
{
    public const string LockFileName = ".suite-config.lock";

    private readonly FileStream _lockStream;
    private int _disposed;

    public string LockFilePath { get; }

    private SuiteFileLock(string lockFilePath, FileStream lockStream)
    {
        LockFilePath = lockFilePath;
        _lockStream = lockStream;
    }

    public static async Task<SuiteFileLock> AcquireAsync(
        string dataDirectory,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        Directory.CreateDirectory(dataDirectory);

        var lockPath = Path.Combine(dataDirectory, LockFileName);
        var effectiveTimeout = timeout ?? TimeSpan.FromSeconds(5);
        var sw = Stopwatch.StartNew();
        var delayMs = 8;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var stream = new FileStream(
                    lockPath,
                    FileMode.OpenOrCreate,
                    FileAccess.ReadWrite,
                    FileShare.None,
                    bufferSize: 1,
                    FileOptions.Asynchronous);

                return new SuiteFileLock(lockPath, stream);
            }
            catch (IOException) when (sw.Elapsed < effectiveTimeout)
            {
                var jitter = Random.Shared.Next(0, 6);
                await Task.Delay(delayMs + jitter, cancellationToken).ConfigureAwait(false);
                delayMs = Math.Min(delayMs * 2, 50);
            }
        }
    }

    public static SuiteFileLock? TryAcquire(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        Directory.CreateDirectory(dataDirectory);
        var lockPath = Path.Combine(dataDirectory, LockFileName);

        try
        {
            var stream = new FileStream(
                lockPath,
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None,
                bufferSize: 1,
                FileOptions.Asynchronous);
            return new SuiteFileLock(lockPath, stream);
        }
        catch (IOException)
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _lockStream.Dispose();
    }

    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }
}
