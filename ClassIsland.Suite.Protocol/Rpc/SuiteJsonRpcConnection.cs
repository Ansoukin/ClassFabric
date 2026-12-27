using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Threading.Channels;
using ClassIsland.Suite.Protocol.Models;

namespace ClassIsland.Suite.Protocol.Rpc;

public delegate ValueTask<JsonElement?> SuiteRequestHandler(
    SuiteJsonRpcConnection connection,
    string method,
    JsonElement? parameters,
    CancellationToken cancellationToken);

public delegate ValueTask SuiteNotificationHandler(
    SuiteJsonRpcConnection connection,
    string method,
    JsonElement? parameters,
    CancellationToken cancellationToken);

/// <summary>
/// 单流全双工 JSON-RPC 2.0 连接：
/// 单读循环解帧后异步派发（避免双向重入死锁），单写协程经有界 Channel 串行写出并支持最新值合并。
/// </summary>
public sealed class SuiteJsonRpcConnection : IAsyncDisposable
{
    private readonly record struct OutboundItem(byte[]? DirectFrame, string? CoalesceKey);

    private readonly Stream _stream;
    private readonly string _requestIdPrefix;
    private readonly SuiteRequestHandler _requestHandler;
    private readonly SuiteNotificationHandler _notificationHandler;
    private readonly SuiteWireTraceBuffer? _traceBuffer;
    private readonly Channel<OutboundItem> _outboundChannel;
    private readonly ConcurrentDictionary<string, byte[]> _coalescedPayloads = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> _coalescedScheduled = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, (TaskCompletionSource<JsonElement?> Tcs, long StartTicks, string Method)> _pendingRequests = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _dispatchThrottle;
    private readonly CancellationTokenSource _lifetimeCts = new();

    private long _requestSequence;
    private int _started;
    private int _disposed;
    private Task? _readerTask;
    private Task? _writerTask;

    public string ConnectionId { get; }
    public string? PeerAppId { get; set; }
    public bool IsConnected => Volatile.Read(ref _disposed) == 0 && !_lifetimeCts.IsCancellationRequested;

    public event Action<SuiteJsonRpcConnection, Exception?>? Disconnected;

    public SuiteJsonRpcConnection(
        Stream stream,
        string requestIdPrefix,
        SuiteRequestHandler requestHandler,
        SuiteNotificationHandler notificationHandler,
        SuiteWireTraceBuffer? traceBuffer = null,
        string? connectionId = null,
        int outboundCapacity = 256,
        int maxConcurrentHandlers = 32)
    {
        _stream = stream;
        _requestIdPrefix = requestIdPrefix;
        _requestHandler = requestHandler;
        _notificationHandler = notificationHandler;
        _traceBuffer = traceBuffer;
        ConnectionId = connectionId ?? Guid.NewGuid().ToString("N")[..12];
        _dispatchThrottle = new SemaphoreSlim(maxConcurrentHandlers, maxConcurrentHandlers);
        _outboundChannel = Channel.CreateBounded<OutboundItem>(new BoundedChannelOptions(outboundCapacity)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.Wait
        });
    }

    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
        {
            return;
        }

        _writerTask = Task.Run(WriterLoopAsync);
        _readerTask = Task.Run(ReaderLoopAsync);
    }

    public async Task<TResult?> InvokeAsync<TParams, TResult>(
        string method,
        TParams? parameters,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var paramElement = parameters is null ? null : SuiteJsonSerializer.SerializeToElement(parameters);
        var resultElement = await InvokeRawAsync(method, paramElement, timeout, cancellationToken).ConfigureAwait(false);
        return SuiteJsonSerializer.Deserialize<TResult>(resultElement);
    }

    public async Task<JsonElement?> InvokeRawAsync(
        string method,
        JsonElement? parameters,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        EnsureOpen();

        var id = $"{_requestIdPrefix}-{Interlocked.Increment(ref _requestSequence)}";
        var tcs = new TaskCompletionSource<JsonElement?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var startTicks = Stopwatch.GetTimestamp();
        _pendingRequests[id] = (tcs, startTicks, method);

        var envelope = new JsonRpcEnvelope
        {
            Id = id,
            Method = method,
            Params = parameters
        };
        var payload = JsonSerializer.SerializeToUtf8Bytes(envelope, SuiteJsonSerializer.Options);
        var frame = SuiteFrameCodec.EncodeFrame(payload);

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetimeCts.Token);
        var effectiveTimeout = timeout ?? SuiteProtocolConstants.DefaultRpcTimeout;
        if (effectiveTimeout > TimeSpan.Zero && effectiveTimeout != Timeout.InfiniteTimeSpan)
        {
            linkedCts.CancelAfter(effectiveTimeout);
        }

        try
        {
            await _outboundChannel.Writer.WriteAsync(new OutboundItem(frame, null), linkedCts.Token).ConfigureAwait(false);
            RecordTrace("out", "req", method, id, payload.Length, null, null, SuiteWireTraceBuffer.RedactSummary(method, parameters));

            using var registration = linkedCts.Token.Register(() =>
            {
                if (_pendingRequests.TryRemove(id, out var pending))
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        pending.Tcs.TrySetCanceled(cancellationToken);
                    }
                    else if (_lifetimeCts.IsCancellationRequested)
                    {
                        pending.Tcs.TrySetException(new IOException($"Connection '{ConnectionId}' closed before '{method}' completed."));
                    }
                    else
                    {
                        pending.Tcs.TrySetException(new SuiteRpcException(
                            SuiteErrorCodes.OperationTimeout,
                            $"RPC call '{method}' timed out after {effectiveTimeout.TotalMilliseconds:0}ms."));
                    }
                }
            });

            return await tcs.Task.ConfigureAwait(false);
        }
        catch
        {
            _pendingRequests.TryRemove(id, out _);
            throw;
        }
    }

    public ValueTask NotifyAsync<TParams>(
        string method,
        TParams? parameters,
        CancellationToken cancellationToken = default)
    {
        var paramElement = parameters is null ? null : SuiteJsonSerializer.SerializeToElement(parameters);
        return NotifyRawAsync(method, paramElement, cancellationToken);
    }

    public async ValueTask NotifyRawAsync(
        string method,
        JsonElement? parameters,
        CancellationToken cancellationToken = default)
    {
        if (!IsConnected)
        {
            return;
        }

        var envelope = new JsonRpcEnvelope
        {
            Method = method,
            Params = parameters
        };
        var payload = JsonSerializer.SerializeToUtf8Bytes(envelope, SuiteJsonSerializer.Options);
        var frame = SuiteFrameCodec.EncodeFrame(payload);

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetimeCts.Token);
        await _outboundChannel.Writer.WriteAsync(new OutboundItem(frame, null), linkedCts.Token).ConfigureAwait(false);
        RecordTrace("out", "notif", method, null, payload.Length, null, null, SuiteWireTraceBuffer.RedactSummary(method, parameters));
    }

    /// <summary>
    /// 按 <paramref name="coalesceKey"/> 以最新值合并策略投递幂等通知；高频状态更新直接覆写未发旧帧。
    /// </summary>
    public bool TryNotifyCoalesced<TParams>(string coalesceKey, string method, TParams? parameters)
    {
        if (!IsConnected)
        {
            return false;
        }

        var paramElement = parameters is null ? null : SuiteJsonSerializer.SerializeToElement(parameters);
        var envelope = new JsonRpcEnvelope
        {
            Method = method,
            Params = paramElement
        };
        var payload = JsonSerializer.SerializeToUtf8Bytes(envelope, SuiteJsonSerializer.Options);
        var frame = SuiteFrameCodec.EncodeFrame(payload);

        // 先写载荷再挂调度标记，配合写协程先摘标记再取载荷，保证高并发下不丢最新状态。
        _coalescedPayloads[coalesceKey] = frame;
        if (_coalescedScheduled.TryAdd(coalesceKey, 0))
        {
            if (!_outboundChannel.Writer.TryWrite(new OutboundItem(null, coalesceKey)))
            {
                _coalescedScheduled.TryRemove(coalesceKey, out _);
                return false;
            }
        }

        RecordTrace("out", "notif-coalesced", method, null, payload.Length, null, null, SuiteWireTraceBuffer.RedactSummary(method, paramElement));
        return true;
    }

    private async Task WriterLoopAsync()
    {
        Exception? failure = null;
        try
        {
            var reader = _outboundChannel.Reader;
            while (await reader.WaitToReadAsync(_lifetimeCts.Token).ConfigureAwait(false))
            {
                while (reader.TryRead(out var item))
                {
                    byte[]? frameToWrite;
                    if (item.CoalesceKey is { } key)
                    {
                        // 必须在取出载荷前移除调度标记，防止消费瞬间的新写入被吞掉。
                        _coalescedScheduled.TryRemove(key, out _);
                        if (!_coalescedPayloads.TryRemove(key, out frameToWrite))
                        {
                            continue;
                        }
                    }
                    else
                    {
                        frameToWrite = item.DirectFrame;
                    }

                    if (frameToWrite is { Length: > 0 })
                    {
                        await SuiteFrameCodec.WriteEncodedFrameAsync(_stream, frameToWrite, _lifetimeCts.Token).ConfigureAwait(false);
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // 正常关闭。
        }
        catch (Exception ex)
        {
            failure = ex;
        }
        finally
        {
            TriggerDisconnect(failure);
        }
    }

    private async Task ReaderLoopAsync()
    {
        Exception? failure = null;
        try
        {
            while (!_lifetimeCts.IsCancellationRequested)
            {
                var payload = await SuiteFrameCodec.ReadPayloadAsync(_stream, _lifetimeCts.Token).ConfigureAwait(false);
                if (payload is null)
                {
                    break;
                }

                JsonRpcEnvelope? envelope;
                try
                {
                    envelope = JsonSerializer.Deserialize<JsonRpcEnvelope>(payload, SuiteJsonSerializer.Options);
                }
                catch (JsonException ex)
                {
                    RecordTrace("in", "parse-error", null, null, payload.Length, SuiteErrorCodes.ParseError, null, ex.Message);
                    continue;
                }

                if (envelope is null)
                {
                    continue;
                }

                if (string.IsNullOrEmpty(envelope.Method))
                {
                    HandleIncomingResponse(envelope, payload.Length);
                }
                else if (!string.IsNullOrEmpty(envelope.Id))
                {
                    RecordTrace("in", "req", envelope.Method, envelope.Id, payload.Length, null, null,
                        SuiteWireTraceBuffer.RedactSummary(envelope.Method, envelope.Params));
                    DispatchRequestOffReadLoop(envelope);
                }
                else
                {
                    RecordTrace("in", "notif", envelope.Method, null, payload.Length, null, null,
                        SuiteWireTraceBuffer.RedactSummary(envelope.Method, envelope.Params));
                    DispatchNotificationOffReadLoop(envelope);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // 正常关闭。
        }
        catch (Exception ex)
        {
            failure = ex;
        }
        finally
        {
            TriggerDisconnect(failure);
        }
    }

    private void HandleIncomingResponse(JsonRpcEnvelope envelope, int payloadBytes)
    {
        if (string.IsNullOrEmpty(envelope.Id) || !_pendingRequests.TryRemove(envelope.Id, out var pending))
        {
            return;
        }

        var elapsedMs = Stopwatch.GetElapsedTime(pending.StartTicks).TotalMilliseconds;
        if (envelope.Error is { } error)
        {
            RecordTrace("in", "err", pending.Method, envelope.Id, payloadBytes, error.Code, elapsedMs, error.Message);
            pending.Tcs.TrySetException(new SuiteRpcException(error.Code, error.Message, error.Data));
        }
        else
        {
            RecordTrace("in", "res", pending.Method, envelope.Id, payloadBytes, null, elapsedMs,
                SuiteWireTraceBuffer.RedactSummary(pending.Method, envelope.Result));
            pending.Tcs.TrySetResult(envelope.Result);
        }
    }

    private void DispatchRequestOffReadLoop(JsonRpcEnvelope envelope)
    {
        _ = Task.Run(async () =>
        {
            var acquired = false;
            var startTicks = Stopwatch.GetTimestamp();
            try
            {
                await _dispatchThrottle.WaitAsync(_lifetimeCts.Token).ConfigureAwait(false);
                acquired = true;

                var result = await _requestHandler(this, envelope.Method!, envelope.Params, _lifetimeCts.Token).ConfigureAwait(false);
                await SendResponseAsync(envelope.Id!, envelope.Method!, result, null, startTicks).ConfigureAwait(false);
            }
            catch (SuiteRpcException rpcEx)
            {
                await SendResponseAsync(
                    envelope.Id!,
                    envelope.Method!,
                    null,
                    new JsonRpcError(rpcEx.Code, rpcEx.Message, rpcEx.ErrorData),
                    startTicks).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_lifetimeCts.IsCancellationRequested)
            {
                // 连接关闭中。
            }
            catch (Exception ex)
            {
                await SendResponseAsync(
                    envelope.Id!,
                    envelope.Method!,
                    null,
                    new JsonRpcError(SuiteErrorCodes.InternalError, ex.Message),
                    startTicks).ConfigureAwait(false);
            }
            finally
            {
                if (acquired)
                {
                    _dispatchThrottle.Release();
                }
            }
        });
    }

    private void DispatchNotificationOffReadLoop(JsonRpcEnvelope envelope)
    {
        _ = Task.Run(async () =>
        {
            var acquired = false;
            try
            {
                await _dispatchThrottle.WaitAsync(_lifetimeCts.Token).ConfigureAwait(false);
                acquired = true;
                await _notificationHandler(this, envelope.Method!, envelope.Params, _lifetimeCts.Token).ConfigureAwait(false);
            }
            catch
            {
                // 通知帧不返回错误响应，吞掉异常以免拖断连接。
            }
            finally
            {
                if (acquired)
                {
                    _dispatchThrottle.Release();
                }
            }
        });
    }

    private async ValueTask SendResponseAsync(
        string id,
        string method,
        JsonElement? result,
        JsonRpcError? error,
        long startTicks)
    {
        if (!IsConnected)
        {
            return;
        }

        // JSON-RPC 2.0 规范要求成功响应必须显式包含 result 字段（即使为 null）。
        var envelope = error is not null
            ? new JsonRpcEnvelope { Id = id, Error = error }
            : new JsonRpcEnvelope { Id = id, Result = result ?? JsonDocument.Parse("null").RootElement.Clone() };

        var payload = JsonSerializer.SerializeToUtf8Bytes(envelope, SuiteJsonSerializer.Options);
        var frame = SuiteFrameCodec.EncodeFrame(payload);

        try
        {
            await _outboundChannel.Writer.WriteAsync(new OutboundItem(frame, null), _lifetimeCts.Token).ConfigureAwait(false);
            var elapsedMs = Stopwatch.GetElapsedTime(startTicks).TotalMilliseconds;
            RecordTrace(
                "out",
                error is null ? "res" : "err",
                method,
                id,
                payload.Length,
                error?.Code,
                elapsedMs,
                error?.Message ?? SuiteWireTraceBuffer.RedactSummary(method, result));
        }
        catch
        {
            // 断开过程中的写出失败直接忽略。
        }
    }

    private void RecordTrace(
        string direction,
        string kind,
        string? method,
        string? requestId,
        int payloadBytes,
        int? errorCode,
        double? durationMs,
        string summary)
    {
        _traceBuffer?.Record(new SuiteWireTraceEntry(
            DateTimeOffset.UtcNow,
            ConnectionId,
            PeerAppId,
            direction,
            kind,
            method,
            requestId,
            payloadBytes,
            errorCode,
            durationMs,
            summary));
    }

    private void EnsureOpen()
    {
        if (!IsConnected)
        {
            throw new IOException($"Suite RPC connection '{ConnectionId}' is closed.");
        }
    }

    private void TriggerDisconnect(Exception? failure)
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _outboundChannel.Writer.TryComplete();
        try
        {
            _lifetimeCts.Cancel();
        }
        catch
        {
            // 忽略取消回调异常。
        }

        foreach (var kv in _pendingRequests)
        {
            if (_pendingRequests.TryRemove(kv.Key, out var pending))
            {
                pending.Tcs.TrySetException(failure ?? new IOException($"Connection '{ConnectionId}' disconnected."));
            }
        }

        try
        {
            _stream.Dispose();
        }
        catch
        {
            // 忽略底层流关闭异常。
        }

        Disconnected?.Invoke(this, failure);
    }

    public async ValueTask DisposeAsync()
    {
        TriggerDisconnect(null);
        var tasks = new List<Task>(2);
        if (_readerTask is not null)
        {
            tasks.Add(_readerTask);
        }

        if (_writerTask is not null)
        {
            tasks.Add(_writerTask);
        }

        if (tasks.Count > 0)
        {
            try
            {
                await Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
            }
            catch
            {
                // 关闭收尾超时不阻塞释放。
            }
        }

        _lifetimeCts.Dispose();
        _dispatchThrottle.Dispose();
    }
}
