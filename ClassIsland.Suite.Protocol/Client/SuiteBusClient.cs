using System.Text.Json;
using ClassIsland.Suite.Protocol.Models;
using ClassIsland.Suite.Protocol.Rpc;
using ClassIsland.Suite.Protocol.Transport;

namespace ClassIsland.Suite.Protocol.Client;

public sealed class SuiteClientOptions
{
    public required string AppId { get; init; }
    public required string DisplayName { get; init; }
    public required string AppVersion { get; init; }
    public required string DataDirectory { get; init; }
    public string SettingsSchemaHash { get; init; } = string.Empty;
    public bool HasUIAccess { get; init; }
    public string? EndpointOverride { get; init; }
    public IReadOnlyList<SuiteCapabilityDescriptor> Capabilities { get; init; } = [];
    public IReadOnlyList<string> SupportedFeatures { get; init; } =
    [
        SuiteFeatures.BidirectionalHello,
        SuiteFeatures.ZeroFlashZOrder,
        SuiteFeatures.HostGatewayV1
    ];
    public Func<IReadOnlyList<SuiteWindowState>>? ActiveWindowsProvider { get; init; }
    public Func<IReadOnlyDictionary<string, string>>? CurrentStatesProvider { get; init; }
}

/// <summary>
/// 独立自治优先的套件总线客户端，内置指数退避重连（0.5s -> 5s）、15s 保活心跳与重连双向快照补齐。
/// </summary>
public sealed class SuiteBusClient : IAsyncDisposable
{
    private readonly SuiteClientOptions _options;
    private readonly ISuiteClientTransport _transport;
    private readonly SuiteWireTraceBuffer _traceBuffer = new();
    private readonly CancellationTokenSource _stopCts = new();

    private SuiteJsonRpcConnection? _connection;
    private Task? _loopTask;
    private int _started;
    private int _disposed;
    private volatile SuiteClientConnectionState _state = SuiteClientConnectionState.StandaloneIdle;

    public SuiteClientConnectionState State => _state;
    public SuiteHelloResponse? LatestHostSnapshot { get; private set; }
    public SuiteWireTraceBuffer WireTrace => _traceBuffer;

    public event Action<SuiteClientConnectionState>? StateChanged;
    public event Action<SuiteHelloResponse>? Synchronized;
    public event Action<SuiteAppearanceSnapshot>? AppearanceChanged;
    public event Action<SuiteIslandBoundsSnapshot>? IslandBoundsChanged;
    public event Action<SuiteZOrderBatchDirective>? ZOrderBatchReceived;
    public event Action<SuiteLessonsSnapshot>? LessonsStateChanged;
    public event Action<IReadOnlyList<SuitePeerAvailability>>? PeersChanged;

    public Func<CancellationToken, ValueTask<SuiteConfigSnapshot>>? ConfigSnapshotHandler { get; set; }
    public Func<SuiteConfigPatchRequest, CancellationToken, ValueTask<SuiteConfigPatchResponse>>? ConfigPatchHandler { get; set; }
    public Func<SuiteActionInvokeRequest, CancellationToken, ValueTask<SuiteActionInvokeResponse>>? ActionInvokeHandler { get; set; }
    public Func<CancellationToken, ValueTask<SuiteBackupPrepareResponse>>? BackupPrepareHandler { get; set; }
    public Func<SuiteLifecyclePrepareRequest, CancellationToken, ValueTask<SuiteLifecyclePrepareResponse>>? PrepareUpdateHandler { get; set; }
    public Func<SuiteLifecyclePrepareRequest, CancellationToken, ValueTask<SuiteLifecyclePrepareResponse>>? PrepareRestoreHandler { get; set; }

    public SuiteBusClient(SuiteClientOptions options, ISuiteClientTransport? transport = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _transport = transport ?? SuiteTransportFactory.CreateClient(options.EndpointOverride);
    }

    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
        {
            return;
        }

        _loopTask = Task.Run(RunConnectionLoopAsync);
    }

    /// <summary>
    /// 执行一次性连接与握手（不启动后台重连循环），适用于单实例 URI 转发或诊断探针。
    /// </summary>
    public async Task<SuiteHelloResponse> ConnectOnceAsync(TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        var effectiveTimeout = timeout ?? SuiteProtocolConstants.DefaultRpcTimeout;
        SetState(SuiteClientConnectionState.Connecting);
        var stream = await _transport.ConnectAsync(effectiveTimeout, cancellationToken).ConfigureAwait(false);
        var connection = new SuiteJsonRpcConnection(
            stream,
            requestIdPrefix: "p",
            HandleIncomingRequestAsync,
            HandleIncomingNotificationAsync,
            _traceBuffer);
        connection.PeerAppId = "host";
        connection.Start();

        try
        {
            SetState(SuiteClientConnectionState.Handshaking);
            var response = await PerformHandshakeAsync(connection, effectiveTimeout, cancellationToken).ConfigureAwait(false);
            _connection = connection;
            LatestHostSnapshot = response;
            SetState(SuiteClientConnectionState.Synchronized);
            Synchronized?.Invoke(response);
            return response;
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            SetState(SuiteClientConnectionState.StandaloneIdle);
            throw;
        }
    }

    public Task<TResult?> InvokeAsync<TParams, TResult>(
        string method,
        TParams? parameters,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var conn = _connection ?? throw new SuiteRpcException(SuiteErrorCodes.PeerUnavailable, "Suite bus host is not connected.");
        return conn.InvokeAsync<TParams, TResult>(method, parameters, timeout, cancellationToken);
    }

    public Task<SuiteZOrderPlacementResult?> RegisterWindowAsync(SuiteZOrderRegisterRequest request, CancellationToken cancellationToken = default) =>
        InvokeAsync<SuiteZOrderRegisterRequest, SuiteZOrderPlacementResult>(SuiteMethods.ZOrderRegisterWindow, request, cancellationToken: cancellationToken);

    public Task<SuiteZOrderPlacementResult?> UpdateWindowAsync(SuiteZOrderUpdateRequest request, CancellationToken cancellationToken = default) =>
        InvokeAsync<SuiteZOrderUpdateRequest, SuiteZOrderPlacementResult>(SuiteMethods.ZOrderUpdateWindow, request, cancellationToken: cancellationToken);

    public Task<object?> UnregisterWindowAsync(string windowId, CancellationToken cancellationToken = default) =>
        InvokeAsync<SuiteZOrderUnregisterRequest, object>(SuiteMethods.ZOrderUnregisterWindow, new SuiteZOrderUnregisterRequest(windowId), cancellationToken: cancellationToken);

    public Task<SuiteLessonsSnapshot?> GetCurrentLessonsAsync(CancellationToken cancellationToken = default) =>
        InvokeAsync<object, SuiteLessonsSnapshot>(SuiteMethods.HostLessonsGetCurrent, null, cancellationToken: cancellationToken);

    public Task<SuiteTodayScheduleSnapshot?> GetTodayScheduleAsync(CancellationToken cancellationToken = default) =>
        InvokeAsync<object, SuiteTodayScheduleSnapshot>(SuiteMethods.HostLessonsGetTodaySchedule, null, cancellationToken: cancellationToken);

    public Task<SuiteTodayScheduleSnapshot?> GetScheduleByDateAsync(string dateIso, CancellationToken cancellationToken = default) =>
        InvokeAsync<SuiteScheduleByDateRequest, SuiteTodayScheduleSnapshot>(SuiteMethods.HostLessonsGetScheduleByDate, new SuiteScheduleByDateRequest(dateIso), cancellationToken: cancellationToken);

    public Task<SuiteWeatherForecastSnapshot?> GetWeatherForecastAsync(CancellationToken cancellationToken = default) =>
        InvokeAsync<object, SuiteWeatherForecastSnapshot>(SuiteMethods.HostWeatherGetForecast, null, cancellationToken: cancellationToken);

    public Task<SuiteIslandBoundsSnapshot?> GetIslandBoundsAsync(CancellationToken cancellationToken = default) =>
        InvokeAsync<object, SuiteIslandBoundsSnapshot>(SuiteMethods.HostWindowGetIslandBounds, null, cancellationToken: cancellationToken);

    public Task<SuiteForegroundWindowSnapshot?> GetForegroundWindowAsync(CancellationToken cancellationToken = default) =>
        InvokeAsync<object, SuiteForegroundWindowSnapshot>(SuiteMethods.HostWindowGetForeground, null, cancellationToken: cancellationToken);

    public Task<SuiteNotificationStateSnapshot?> GetNotificationStateAsync(CancellationToken cancellationToken = default) =>
        InvokeAsync<object, SuiteNotificationStateSnapshot>(SuiteMethods.HostNotificationGetState, null, cancellationToken: cancellationToken);

    public Task<IReadOnlyList<SuiteWorkflowSummary>?> ListWorkflowsAsync(CancellationToken cancellationToken = default) =>
        InvokeAsync<object, IReadOnlyList<SuiteWorkflowSummary>>(SuiteMethods.HostAutomationListWorkflows, null, cancellationToken: cancellationToken);

    public Task<SuiteHostAppInfoSnapshot?> GetHostAppInfoAsync(CancellationToken cancellationToken = default) =>
        InvokeAsync<object, SuiteHostAppInfoSnapshot>(SuiteMethods.HostSystemGetAppInfo, null, cancellationToken: cancellationToken);

    public Task<SuiteSpeechSpeakResponse?> ClearSpeechQueueAsync(CancellationToken cancellationToken = default) =>
        InvokeAsync<object, SuiteSpeechSpeakResponse>(SuiteMethods.HostSpeechClear, null, cancellationToken: cancellationToken);

    public Task<SuiteAudioPlayResponse?> PlayAudioAsync(SuiteAudioPlayRequest request, CancellationToken cancellationToken = default) =>
        InvokeAsync<SuiteAudioPlayRequest, SuiteAudioPlayResponse>(SuiteMethods.HostAudioPlay, request, cancellationToken: cancellationToken);

    public Task EmitSignalAsync(string signalName, bool isRevert = false, CancellationToken cancellationToken = default) =>
        InvokeAsync<SuiteEmitSignalRequest, object>(SuiteMethods.HostAutomationEmitSignal, new SuiteEmitSignalRequest(signalName, isRevert), cancellationToken: cancellationToken);

    public Task<IReadOnlyList<SuiteSubjectInfo>?> GetSubjectsAsync(CancellationToken cancellationToken = default) =>
        InvokeAsync<object, IReadOnlyList<SuiteSubjectInfo>>(SuiteMethods.HostProfileGetSubjects, null, cancellationToken: cancellationToken);

    public Task<SuiteProfileSummarySnapshot?> GetProfileSummaryAsync(CancellationToken cancellationToken = default) =>
        InvokeAsync<object, SuiteProfileSummarySnapshot>(SuiteMethods.HostProfileGetSummary, null, cancellationToken: cancellationToken);

    public Task<SuiteExactTimeSnapshot?> GetExactTimeAsync(CancellationToken cancellationToken = default) =>
        InvokeAsync<object, SuiteExactTimeSnapshot>(SuiteMethods.HostTimeGet, null, cancellationToken: cancellationToken);

    public Task<SuiteWeatherSnapshot?> GetWeatherAsync(CancellationToken cancellationToken = default) =>
        InvokeAsync<object, SuiteWeatherSnapshot>(SuiteMethods.HostWeatherGetCurrent, null, cancellationToken: cancellationToken);

    public Task<SuiteAppearanceSnapshot?> GetAppearanceAsync(CancellationToken cancellationToken = default) =>
        InvokeAsync<object, SuiteAppearanceSnapshot>(SuiteMethods.HostAppearanceGet, null, cancellationToken: cancellationToken);

    public Task<SuiteNotifyResponse?> NotifyHostAsync(SuiteNotifyRequest request, CancellationToken cancellationToken = default) =>
        InvokeAsync<SuiteNotifyRequest, SuiteNotifyResponse>(SuiteMethods.HostNotify, request, cancellationToken: cancellationToken);

    public Task<SuiteSpeechSpeakResponse?> SpeakAsync(SuiteSpeechSpeakRequest request, CancellationToken cancellationToken = default) =>
        InvokeAsync<SuiteSpeechSpeakRequest, SuiteSpeechSpeakResponse>(SuiteMethods.HostSpeechSpeak, request, cancellationToken: cancellationToken);

    public Task<SuiteUriNavigateResponse?> NavigateUriAsync(string uri, CancellationToken cancellationToken = default) =>
        InvokeAsync<SuiteUriNavigateRequest, SuiteUriNavigateResponse>(SuiteMethods.HostUriNavigate, new SuiteUriNavigateRequest(uri), cancellationToken: cancellationToken);

    public Task<SuiteAuthVerifyResponse?> VerifyAuthAsync(string level = "user", CancellationToken cancellationToken = default) =>
        InvokeAsync<SuiteAuthVerifyRequest, SuiteAuthVerifyResponse>(SuiteMethods.HostAuthVerify, new SuiteAuthVerifyRequest(level), TimeSpan.FromMinutes(2), cancellationToken);

    public Task<SuiteWriterAuthResponse?> AuthenticateWriterAsync(string bearerToken, CancellationToken cancellationToken = default) =>
        InvokeAsync<SuiteWriterAuthRequest, SuiteWriterAuthResponse>(SuiteMethods.SuiteAuthenticateWriter, new SuiteWriterAuthRequest(bearerToken), cancellationToken: cancellationToken);

    public Task<IReadOnlyList<SuitePeerAvailability>?> ListPeersAsync(CancellationToken cancellationToken = default) =>
        InvokeAsync<object, IReadOnlyList<SuitePeerAvailability>>(SuiteMethods.SuiteListPeers, null, cancellationToken: cancellationToken);

    public Task<SuiteInvokeByCapabilityResponse?> InvokeByCapabilityAsync(SuiteInvokeByCapabilityRequest request, CancellationToken cancellationToken = default) =>
        InvokeAsync<SuiteInvokeByCapabilityRequest, SuiteInvokeByCapabilityResponse>(
            SuiteMethods.SuiteInvokeByCapability,
            request,
            TimeSpan.FromMilliseconds(Math.Max(1000, request.TimeoutMs + 500)),
            cancellationToken);

    public Task EmitAutomationEventAsync(string eventId, string? payloadJson = null, CancellationToken cancellationToken = default) =>
        InvokeAsync<SuiteAutomationEmitEventRequest, object>(SuiteMethods.AutomationEmitEvent, new SuiteAutomationEmitEventRequest(eventId, payloadJson), cancellationToken: cancellationToken);

    public Task ReportAutomationStateAsync(IReadOnlyDictionary<string, string?> states, CancellationToken cancellationToken = default) =>
        InvokeAsync<SuiteAutomationReportStateRequest, object>(SuiteMethods.AutomationReportState, new SuiteAutomationReportStateRequest(states), cancellationToken: cancellationToken);

    private async Task RunConnectionLoopAsync()
    {
        var backoffMs = 500;
        var rapidReconnectAttempts = 0;
        var hasReportedInitialConnect = false;

        while (!_stopCts.IsCancellationRequested)
        {
            SuiteJsonRpcConnection? current = null;
            try
            {
                if (rapidReconnectAttempts > 0)
                {
                    SetState(SuiteClientConnectionState.Reconnecting);
                }
                else if (!hasReportedInitialConnect)
                {
                    hasReportedInitialConnect = true;
                    SetState(SuiteClientConnectionState.Connecting);
                }

                var stream = await _transport.ConnectAsync(TimeSpan.FromSeconds(2), _stopCts.Token).ConfigureAwait(false);
                var disconnectTcs = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);

                current = new SuiteJsonRpcConnection(
                    stream,
                    requestIdPrefix: "p",
                    HandleIncomingRequestAsync,
                    HandleIncomingNotificationAsync,
                    _traceBuffer);
                current.PeerAppId = "host";
                current.Disconnected += (_, ex) => disconnectTcs.TrySetResult(ex);
                current.Start();

                SetState(SuiteClientConnectionState.Handshaking);
                var helloResponse = await PerformHandshakeAsync(current, SuiteProtocolConstants.DefaultRpcTimeout, _stopCts.Token).ConfigureAwait(false);

                _connection = current;
                LatestHostSnapshot = helloResponse;
                backoffMs = 500;
                rapidReconnectAttempts = 0;
                SetState(SuiteClientConnectionState.Synchronized);
                Synchronized?.Invoke(helloResponse);

                await RunHeartbeatUntilDisconnectedAsync(current, disconnectTcs.Task, _stopCts.Token).ConfigureAwait(false);

                // 断连后首轮 200ms 快速重连，覆盖宿主热重启场景。
                rapidReconnectAttempts = 1;
                SetState(SuiteClientConnectionState.Reconnecting);
                await Task.Delay(200, _stopCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_stopCts.IsCancellationRequested)
            {
                break;
            }
            catch
            {
                if (rapidReconnectAttempts is > 0 and < 3)
                {
                    rapidReconnectAttempts++;
                    SetState(SuiteClientConnectionState.Reconnecting);
                    await Task.Delay(250, _stopCts.Token).ConfigureAwait(false);
                }
                else
                {
                    rapidReconnectAttempts = 0;
                    SetState(SuiteClientConnectionState.StandaloneIdle);
                    try
                    {
                        await Task.Delay(backoffMs, _stopCts.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }

                    backoffMs = Math.Min(backoffMs * 2, 30000);
                }
            }
            finally
            {
                if (ReferenceEquals(_connection, current))
                {
                    _connection = null;
                }

                if (current is not null)
                {
                    await current.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        SetState(SuiteClientConnectionState.GracefulStopping);
    }

    private async Task<SuiteHelloResponse> PerformHandshakeAsync(
        SuiteJsonRpcConnection connection,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var activeWindows = _options.ActiveWindowsProvider?.Invoke() ?? [];
        var currentStates = _options.CurrentStatesProvider?.Invoke() ?? new Dictionary<string, string>();
        var request = new SuiteHelloRequest(
            AppId: _options.AppId,
            DisplayName: _options.DisplayName,
            AppVersion: _options.AppVersion,
            ProtocolMajor: SuiteProtocolConstants.ProtocolMajor,
            ProtocolMinor: SuiteProtocolConstants.ProtocolMinor,
            SupportedFeatures: _options.SupportedFeatures,
            ProcessId: Environment.ProcessId,
            HasUIAccess: _options.HasUIAccess,
            DataDirectory: _options.DataDirectory,
            SettingsSchemaHash: _options.SettingsSchemaHash,
            Capabilities: _options.Capabilities,
            ActiveWindows: activeWindows,
            CurrentStates: currentStates);

        var response = await connection.InvokeAsync<SuiteHelloRequest, SuiteHelloResponse>(
            SuiteMethods.SuiteHello,
            request,
            timeout,
            cancellationToken).ConfigureAwait(false);

        return response ?? throw new SuiteRpcException(SuiteErrorCodes.InternalError, "Host returned empty suite.hello response.");
    }

    private async Task RunHeartbeatUntilDisconnectedAsync(
        SuiteJsonRpcConnection connection,
        Task disconnectTask,
        CancellationToken cancellationToken)
    {
        var missed = 0;
        using var timer = new PeriodicTimer(SuiteProtocolConstants.HeartbeatInterval);

        while (!cancellationToken.IsCancellationRequested && !disconnectTask.IsCompleted)
        {
            var tickTask = timer.WaitForNextTickAsync(cancellationToken).AsTask();
            var completed = await Task.WhenAny(disconnectTask, tickTask).ConfigureAwait(false);
            if (completed == disconnectTask)
            {
                return;
            }

            if (!await tickTask.ConfigureAwait(false))
            {
                return;
            }

            try
            {
                await connection.InvokeAsync<object, SuitePingResponse>(
                    SuiteMethods.SuitePing,
                    null,
                    SuiteProtocolConstants.DefaultRpcTimeout,
                    cancellationToken).ConfigureAwait(false);
                missed = 0;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch
            {
                missed++;
                if (missed >= SuiteProtocolConstants.MaxMissedHeartbeats)
                {
                    return;
                }
            }
        }
    }

    private async ValueTask<JsonElement?> HandleIncomingRequestAsync(
        SuiteJsonRpcConnection connection,
        string method,
        JsonElement? parameters,
        CancellationToken cancellationToken)
    {
        switch (method)
        {
            case SuiteMethods.SuitePing:
                return SuiteJsonSerializer.SerializeToElement(new SuitePingResponse(DateTimeOffset.UtcNow));

            case SuiteMethods.ConfigGetSnapshot when ConfigSnapshotHandler is not null:
                return SuiteJsonSerializer.SerializeToElement(await ConfigSnapshotHandler(cancellationToken).ConfigureAwait(false));

            case SuiteMethods.ConfigPatch when ConfigPatchHandler is not null:
            {
                var req = SuiteJsonSerializer.Deserialize<SuiteConfigPatchRequest>(parameters)
                    ?? throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "Missing config.patch parameters.");
                return SuiteJsonSerializer.SerializeToElement(await ConfigPatchHandler(req, cancellationToken).ConfigureAwait(false));
            }

            case SuiteMethods.ActionInvoke when ActionInvokeHandler is not null:
            {
                var req = SuiteJsonSerializer.Deserialize<SuiteActionInvokeRequest>(parameters)
                    ?? throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "Missing action.invoke parameters.");
                return SuiteJsonSerializer.SerializeToElement(await ActionInvokeHandler(req, cancellationToken).ConfigureAwait(false));
            }

            case SuiteMethods.BackupPrepare when BackupPrepareHandler is not null:
                return SuiteJsonSerializer.SerializeToElement(await BackupPrepareHandler(cancellationToken).ConfigureAwait(false));

            case SuiteMethods.LifecyclePrepareUpdate when PrepareUpdateHandler is not null:
            {
                var req = SuiteJsonSerializer.Deserialize<SuiteLifecyclePrepareRequest>(parameters)
                    ?? new SuiteLifecyclePrepareRequest("update");
                return SuiteJsonSerializer.SerializeToElement(await PrepareUpdateHandler(req, cancellationToken).ConfigureAwait(false));
            }

            case SuiteMethods.LifecyclePrepareRestore when PrepareRestoreHandler is not null:
            {
                var req = SuiteJsonSerializer.Deserialize<SuiteLifecyclePrepareRequest>(parameters)
                    ?? new SuiteLifecyclePrepareRequest("restore");
                return SuiteJsonSerializer.SerializeToElement(await PrepareRestoreHandler(req, cancellationToken).ConfigureAwait(false));
            }

            default:
                throw new SuiteRpcException(SuiteErrorCodes.MethodNotFound, $"Client does not handle method '{method}'.");
        }
    }

    private ValueTask HandleIncomingNotificationAsync(
        SuiteJsonRpcConnection connection,
        string method,
        JsonElement? parameters,
        CancellationToken cancellationToken)
    {
        switch (method)
        {
            case SuiteNotifications.AppearanceChanged:
                if (SuiteJsonSerializer.Deserialize<SuiteAppearanceSnapshot>(parameters) is { } appearance)
                {
                    AppearanceChanged?.Invoke(appearance);
                }
                break;

            case SuiteNotifications.IslandBoundsChanged:
                if (SuiteJsonSerializer.Deserialize<SuiteIslandBoundsSnapshot>(parameters) is { } bounds)
                {
                    IslandBoundsChanged?.Invoke(bounds);
                }
                break;

            case SuiteNotifications.ZOrderApplyBatch:
                if (SuiteJsonSerializer.Deserialize<SuiteZOrderBatchDirective>(parameters) is { } directive)
                {
                    ZOrderBatchReceived?.Invoke(directive);
                }
                break;

            case SuiteNotifications.LessonsStateChanged:
                if (SuiteJsonSerializer.Deserialize<SuiteLessonsSnapshot>(parameters) is { } lessons)
                {
                    LessonsStateChanged?.Invoke(lessons);
                }
                break;

            case SuiteNotifications.PeersChanged:
                if (SuiteJsonSerializer.Deserialize<List<SuitePeerAvailability>>(parameters) is { } peers)
                {
                    PeersChanged?.Invoke(peers);
                }
                break;
        }

        return ValueTask.CompletedTask;
    }

    private void SetState(SuiteClientConnectionState next)
    {
        if (_state == next)
        {
            return;
        }

        _state = next;
        StateChanged?.Invoke(next);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        SetState(SuiteClientConnectionState.GracefulStopping);
        try
        {
            _stopCts.Cancel();
        }
        catch
        {
            // 忽略取消异常。
        }

        if (_connection is { } conn)
        {
            _connection = null;
            await conn.DisposeAsync().ConfigureAwait(false);
        }

        if (_loopTask is not null)
        {
            try
            {
                await _loopTask.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
            }
            catch
            {
                // 关闭收尾超时不阻塞释放。
            }
        }

        _stopCts.Dispose();
    }
}
