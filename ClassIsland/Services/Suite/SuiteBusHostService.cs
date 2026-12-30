using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Abstractions.Services.Management;
using ClassIsland.Core.Abstractions.Services.SpeechService;
using ClassIsland.Core.Models.Theming;
using ClassIsland.Models.Rules;
using ClassIsland.Services.Automation.Triggers;
using ClassIsland.Services.Suite.Gateways;
using ClassIsland.Suite.Protocol;
using ClassIsland.Suite.Protocol.Client;
using ClassIsland.Suite.Protocol.Models;
using ClassIsland.Suite.Protocol.Rpc;
using ClassIsland.Suite.Protocol.Storage;
using ClassIsland.Suite.Protocol.Transport;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Services.Suite;

/// <summary>
/// Fabric Bus 统一宿主中枢：
/// 同时托管现代套件通道（ClassIsland.Suite.v1 Named Pipe + JSON-RPC 2.0）与上游兼容通道（ClassIsland.Shared.IPC），
/// 集中管理同侪发现、CAS 防僵尸重连、模块化能力网关、外观/课表镜像推送与窗口层级调度。
/// </summary>
public sealed class SuiteBusHostService : IHostedService, ISuiteBusHostService, IDisposable
{
    private sealed class ConnectedPeerSession
    {
        public required SuiteJsonRpcConnection Connection { get; init; }
        public required SuitePeerIdentity Identity { get; init; }
        public volatile SuiteConnectionRole Role = SuiteConnectionRole.SuiteReadOnly;
        public string? AppId { get; set; }
        public string? DisplayName { get; set; }
        public string? AppVersion { get; set; }
        public string? DataDirectory { get; set; }
        public string? SettingsSchemaHash { get; set; }
        public IReadOnlyList<SuiteCapabilityDescriptor> Capabilities { get; set; } = [];
        public ConcurrentDictionary<string, string> States { get; } = new(StringComparer.Ordinal);
    }

    private readonly ILogger<SuiteBusHostService> _logger;
    private readonly IIpcService _legacyIpcService;
    private readonly ILessonsService _lessonsService;
    private readonly IProfileService _profileService;
    private readonly IThemeService _themeService;
    private readonly IExactTimeService _exactTimeService;
    private readonly IWeatherService _weatherService;
    private readonly INotificationHostService _notificationHostService;
    private readonly ISpeechService _speechService;
    private readonly IAudioService _audioService;
    private readonly IUriNavigationService _uriNavigationService;
    private readonly IManagementService _managementService;
    private readonly IRulesetService _rulesetService;
    private readonly SignalTriggerHandlerService _signalTriggerHandlerService;
    private readonly SettingsService _settingsService;
    private readonly IServiceProvider _serviceProvider;

    private readonly SuiteWireTraceBuffer _wireTrace = new(200);
    private readonly SuiteGatewayRouter _gatewayRouter = new();
    private readonly SuiteRegistryStore _registryStore = new();
    private readonly LessonsGatewayModule _lessonsGateway;
    private readonly TimeAndWeatherGatewayModule _timeAndWeatherGateway;

    private readonly ConcurrentDictionary<string, ConnectedPeerSession> _sessionsByConnectionId = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, ConnectedPeerSession> _sessionsByAppId = new(StringComparer.OrdinalIgnoreCase);
    private readonly byte[] _writerSessionTokenBytes = RandomNumberGenerator.GetBytes(32);

    private readonly CancellationTokenSource _stopCts = new();
    private volatile SuiteRegistryDocument _cachedRegistry = SuiteRegistryDocument.CreateEmpty();
    private ISuiteServerTransport? _transport;
    private Task? _acceptLoopTask;
    private int _busStarted;
    private int _legacyIpcStarted;
    private int _disposed;

    public string EndpointName => _transport?.EndpointName ?? string.Empty;
    public bool IsRunning => Volatile.Read(ref _busStarted) == 1 && Volatile.Read(ref _disposed) == 0;
    public bool HostHasUIAccess => _transport?.HostHasUIAccess ?? false;
    public SuiteWireTraceBuffer WireTrace => _wireTrace;
    public WindowZOrderCoordinator ZOrderCoordinator { get; }

    /// <summary>
    /// 仅供本进程内部受信任启动器（如后续 MCP 桥接进程启动）读取的当前会话随机写令牌。
    /// </summary>
    internal string WriterSessionToken => Convert.ToHexString(_writerSessionTokenBytes).ToLowerInvariant();

    public event EventHandler<SuiteAutomationEventReceivedArgs>? AutomationEventReceived;
    public event EventHandler<IReadOnlyList<SuitePeerAvailability>>? PeersChanged;

    public SuiteBusHostService(
        ILogger<SuiteBusHostService> logger,
        ILogger<WindowZOrderCoordinator> zOrderLogger,
        IIpcService legacyIpcService,
        ILessonsService lessonsService,
        IProfileService profileService,
        IThemeService themeService,
        IExactTimeService exactTimeService,
        IWeatherService weatherService,
        INotificationHostService notificationHostService,
        ISpeechService speechService,
        IAudioService audioService,
        IUriNavigationService uriNavigationService,
        IManagementService managementService,
        IRulesetService rulesetService,
        SignalTriggerHandlerService signalTriggerHandlerService,
        SettingsService settingsService,
        IServiceProvider serviceProvider)
    {
        _logger = logger;
        _legacyIpcService = legacyIpcService;
        _lessonsService = lessonsService;
        _profileService = profileService;
        _themeService = themeService;
        _exactTimeService = exactTimeService;
        _weatherService = weatherService;
        _notificationHostService = notificationHostService;
        _speechService = speechService;
        _audioService = audioService;
        _uriNavigationService = uriNavigationService;
        _managementService = managementService;
        _rulesetService = rulesetService;
        _signalTriggerHandlerService = signalTriggerHandlerService;
        _settingsService = settingsService;
        _serviceProvider = serviceProvider;

        ZOrderCoordinator = new WindowZOrderCoordinator(
            zOrderLogger,
            connId => _sessionsByConnectionId.TryGetValue(connId, out var session) ? session.Connection : null);
        ZOrderCoordinator.OverlayPolicy = MapOverlayPolicy(_settingsService.Settings.SuiteIslandOverlayPolicy);

        _lessonsGateway = new LessonsGatewayModule(_lessonsService, _profileService, _exactTimeService);
        _timeAndWeatherGateway = new TimeAndWeatherGatewayModule(_exactTimeService, _weatherService, _themeService, _settingsService);

        _gatewayRouter.RegisterModule(_lessonsGateway);
        _gatewayRouter.RegisterModule(new ProfileGatewayModule(_profileService));
        _gatewayRouter.RegisterModule(_timeAndWeatherGateway);
        _gatewayRouter.RegisterModule(new InteractiveHostGatewayModule(
            _notificationHostService,
            _speechService,
            _audioService,
            _uriNavigationService,
            _managementService,
            _settingsService));
        _gatewayRouter.RegisterModule(new AutomationGatewayModule(
            _serviceProvider,
            _signalTriggerHandlerService,
            OnPeerAutomationEvent,
            OnPeerAutomationStateReported));
        _gatewayRouter.RegisterModule(new WindowAndSystemGatewayModule(
            ZOrderCoordinator,
            _managementService,
            _settingsService));

        _rulesetService.RegisterRuleHandler("classisland.suite.state", EvaluateSuiteStateRule);
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        // 主总线在 PostStartup 就绪后由 StartBus() 启动，避免在极早期初始化阶段接受外部连接。
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await ShutdownAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// 统一启动 Fabric Bus 现代套件通道与上游兼容 IPC 通道。
    /// </summary>
    public void StartBus()
    {
        StartLegacyCompatEndpoint();

        if (Interlocked.Exchange(ref _busStarted, 1) != 0)
        {
            return;
        }

        if (OperatingSystem.IsAndroid())
        {
            return;
        }

        try
        {
            _transport = SuiteTransportFactory.CreateServer();
            ZOrderCoordinator.OverlayPolicy = MapOverlayPolicy(_settingsService.Settings.SuiteIslandOverlayPolicy);
            ZOrderCoordinator.Initialize(_transport.HostHasUIAccess);
            SubscribeHostSignals();
            _ = RefreshRegistryCacheAsync();
            _acceptLoopTask = Task.Run(() => RunAcceptLoopAsync(_transport, _stopCts.Token));
            _logger.LogInformation("Fabric Bus 已启动，监听端点：{Endpoint}（UIAccess={HasUIAccess}）。",
                _transport.EndpointName, _transport.HostHasUIAccess);
        }
        catch (Exception ex)
        {
            Interlocked.Exchange(ref _busStarted, 0);
            _logger.LogError(ex, "启动 Fabric Bus 现代套件通道失败。");
        }
    }

    /// <summary>
    /// 供重复启动实例将 <c>--uri</c> 优先经 Fabric Bus 现代通道转发至已运行宿主。
    /// </summary>
    public static async Task<bool> TryForwardUriToRunningHostAsync(string uri, TimeSpan? timeout = null)
    {
        if (string.IsNullOrWhiteSpace(uri))
        {
            return false;
        }

        var options = new SuiteClientOptions
        {
            AppId = "classisland.uri-forwarder",
            DisplayName = "URI Forwarder",
            AppVersion = App.AppVersion,
            DataDirectory = Path.GetTempPath()
        };

        await using var client = new SuiteBusClient(options);
        try
        {
            var effectiveTimeout = timeout ?? TimeSpan.FromMilliseconds(1200);
            await client.ConnectOnceAsync(effectiveTimeout).ConfigureAwait(false);
            var response = await client.NavigateUriAsync(uri).ConfigureAwait(false);
            return response?.Navigated == true;
        }
        catch
        {
            return false;
        }
    }

    public IReadOnlyList<SuitePeerAvailability> GetPeersSnapshot()
    {
        var result = new Dictionary<string, SuitePeerAvailability>(StringComparer.OrdinalIgnoreCase);

        var doc = _cachedRegistry;
        foreach (var (appId, entry) in doc.Suites)
        {
            result[appId] = new SuitePeerAvailability(
                AppId: entry.AppId,
                DisplayName: entry.DisplayName,
                Version: entry.Version,
                IsInstalled: !string.IsNullOrWhiteSpace(entry.ExecutablePath) && File.Exists(entry.ExecutablePath),
                IsOnline: false,
                HasUIAccess: false,
                ProvidedCapabilities: entry.ProvidedCapabilities);
        }

        foreach (var (appId, session) in _sessionsByAppId)
        {
            if (!session.Connection.IsConnected)
            {
                continue;
            }

            var caps = session.Capabilities.Select(c => c.Id).ToList();
            result[appId] = new SuitePeerAvailability(
                AppId: appId,
                DisplayName: session.DisplayName ?? appId,
                Version: session.AppVersion ?? "0.0.0.0",
                IsInstalled: true,
                IsOnline: true,
                HasUIAccess: session.Identity.HasUIAccess,
                ProvidedCapabilities: caps);
        }

        return result.Values.OrderBy(p => p.AppId, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public IReadOnlyList<SuiteRegistryEntry> GetRegistryEntriesSnapshot()
    {
        return _cachedRegistry.Suites.Values
            .OrderBy(e => e.AppId, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<IReadOnlyList<SuiteRegistryEntry>> RefreshRegistryEntriesAsync(CancellationToken cancellationToken = default)
    {
        await RefreshRegistryCacheAsync(cancellationToken).ConfigureAwait(false);
        return GetRegistryEntriesSnapshot();
    }

    public bool TryGetRegistryEntry(string appId, out SuiteRegistryEntry? entry)
    {
        if (string.IsNullOrWhiteSpace(appId))
        {
            entry = null;
            return false;
        }

        return _cachedRegistry.Suites.TryGetValue(appId, out entry);
    }

    public IReadOnlyList<SuiteCapabilityDescriptor> GetPeerCapabilities(string appId)
    {
        if (_sessionsByAppId.TryGetValue(appId, out var session) && session.Connection.IsConnected)
        {
            return session.Capabilities;
        }

        if (_cachedRegistry.Suites.TryGetValue(appId, out var entry))
        {
            return entry.ProvidedCapabilities
                .Select(id => new SuiteCapabilityDescriptor(
                    Id: id,
                    Kind: "action",
                    Risk: SuiteCapabilityRisk.InvokeUi,
                    SupportsRevert: false,
                    SupportsColdLaunch: entry.QuickLaunchArgs?.ContainsKey(id) == true,
                    LocalizedTitle: new Dictionary<string, string> { ["zh-Hans"] = id }))
                .ToList();
        }

        return [];
    }

    public async Task<bool> LaunchPeerAsync(
        string appId,
        string? arguments = null,
        CancellationToken cancellationToken = default)
    {
        await RefreshRegistryCacheAsync(cancellationToken).ConfigureAwait(false);
        if (!_cachedRegistry.Suites.TryGetValue(appId, out var entry))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(entry.ExecutablePath) || !File.Exists(entry.ExecutablePath))
        {
            return false;
        }

        try
        {
            var workingDir = !string.IsNullOrWhiteSpace(entry.InstallDir) && Directory.Exists(entry.InstallDir)
                ? entry.InstallDir
                : Path.GetDirectoryName(entry.ExecutablePath) ?? string.Empty;
            Process.Start(new ProcessStartInfo
            {
                FileName = entry.ExecutablePath,
                Arguments = arguments ?? string.Empty,
                UseShellExecute = true,
                WorkingDirectory = workingDir
            });
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "启动拓展应用 {AppId} 失败。", appId);
            return false;
        }
    }

    public async Task<SuiteActionInvokeResponse> InvokePeerActionOrLaunchAsync(
        string appId,
        SuiteActionInvokeRequest request,
        bool allowColdLaunch,
        CancellationToken cancellationToken = default)
    {
        if (_sessionsByAppId.TryGetValue(appId, out var session) && session.Connection.IsConnected)
        {
            return await InvokePeerActionAsync(appId, request, cancellationToken).ConfigureAwait(false);
        }

        if (!allowColdLaunch)
        {
            return new SuiteActionInvokeResponse(false, Error: $"拓展应用 '{appId}' 当前未运行。");
        }

        await RefreshRegistryCacheAsync(cancellationToken).ConfigureAwait(false);
        if (!_cachedRegistry.Suites.TryGetValue(appId, out var entry) ||
            string.IsNullOrWhiteSpace(entry.ExecutablePath) ||
            !File.Exists(entry.ExecutablePath))
        {
            return new SuiteActionInvokeResponse(false, Error: $"未找到已安装的拓展应用 '{appId}'。");
        }

        var args = string.Empty;
        if (entry.QuickLaunchArgs is not null &&
            entry.QuickLaunchArgs.TryGetValue(request.ActionId, out var template))
        {
            args = ExpandQuickLaunchArgs(template, request.ArgsJson);
        }

        var launched = await LaunchPeerAsync(appId, args, cancellationToken).ConfigureAwait(false);
        return launched
            ? new SuiteActionInvokeResponse(true)
            : new SuiteActionInvokeResponse(false, Error: $"无法启动拓展应用 '{appId}'。");
    }

    public IReadOnlyList<string> GetLegacyIpcPeerNames()
    {
        return _legacyIpcService is IpcService concrete
            ? concrete.GetConnectedPeerNames()
            : [];
    }

    public bool TryGetPeerState(string appId, string stateKey, out string? value)
    {
        if (_sessionsByAppId.TryGetValue(appId, out var session) &&
            session.Connection.IsConnected &&
            session.States.TryGetValue(stateKey, out var found))
        {
            value = found;
            return true;
        }

        value = null;
        return false;
    }

    public async Task<SuiteConfigSnapshot?> GetPeerConfigSnapshotAsync(
        string appId,
        IReadOnlyDictionary<string, string>? storageTargets = null,
        CancellationToken cancellationToken = default)
    {
        if (_sessionsByAppId.TryGetValue(appId, out var session) && session.Connection.IsConnected)
        {
            return await session.Connection.InvokeAsync<object, SuiteConfigSnapshot>(
                SuiteMethods.ConfigGetSnapshot,
                null,
                SuiteProtocolConstants.ConfigRpcTimeout,
                cancellationToken).ConfigureAwait(false);
        }

        var dataDir = await ResolvePeerDataDirectoryAsync(appId, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(dataDir))
        {
            return null;
        }

        var store = new SuiteSettingsFileStore(dataDir);
        return await store.ReadSnapshotAsync(storageTargets, cancellationToken).ConfigureAwait(false);
    }

    public async Task<SuiteConfigPatchResponse?> PatchPeerConfigAsync(
        string appId,
        SuiteConfigPatchRequest request,
        IReadOnlyDictionary<string, string>? storageTargets = null,
        CancellationToken cancellationToken = default)
    {
        if (_sessionsByAppId.TryGetValue(appId, out var session) && session.Connection.IsConnected)
        {
            return await session.Connection.InvokeAsync<SuiteConfigPatchRequest, SuiteConfigPatchResponse>(
                SuiteMethods.ConfigPatch,
                request,
                SuiteProtocolConstants.ConfigRpcTimeout,
                cancellationToken).ConfigureAwait(false);
        }

        var dataDir = await ResolvePeerDataDirectoryAsync(appId, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(dataDir))
        {
            return null;
        }

        var store = new SuiteSettingsFileStore(dataDir);
        return await store.ApplyPatchAsync(request, storageTargets, cancellationToken).ConfigureAwait(false);
    }

    public async Task<SuiteActionInvokeResponse> InvokePeerActionAsync(
        string appId,
        SuiteActionInvokeRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_sessionsByAppId.TryGetValue(appId, out var session) || !session.Connection.IsConnected)
        {
            return new SuiteActionInvokeResponse(false, Error: $"套件 '{appId}' 当前未在线。");
        }

        var timeout = TimeSpan.FromMilliseconds(Math.Clamp(request.TimeoutMs, 500, 10000));
        var response = await session.Connection.InvokeAsync<SuiteActionInvokeRequest, SuiteActionInvokeResponse>(
            SuiteMethods.ActionInvoke,
            request,
            timeout,
            cancellationToken).ConfigureAwait(false);
        return response ?? new SuiteActionInvokeResponse(false, Error: "对端未返回有效响应。");
    }

    public async Task<SuiteBackupPrepareResponse?> PreparePeerBackupAsync(
        string appId,
        CancellationToken cancellationToken = default)
    {
        if (!_sessionsByAppId.TryGetValue(appId, out var session) || !session.Connection.IsConnected)
        {
            return null;
        }

        return await session.Connection.InvokeAsync<object, SuiteBackupPrepareResponse>(
            SuiteMethods.BackupPrepare,
            null,
            SuiteProtocolConstants.DefaultRpcTimeout,
            cancellationToken).ConfigureAwait(false);
    }

    public Task<SuiteLifecyclePrepareResponse?> PreparePeerUpdateAsync(
        string appId,
        string reason,
        CancellationToken cancellationToken = default) =>
        SendLifecyclePrepareAsync(appId, SuiteMethods.LifecyclePrepareUpdate, reason, cancellationToken);

    public Task<SuiteLifecyclePrepareResponse?> PreparePeerRestoreAsync(
        string appId,
        string reason,
        CancellationToken cancellationToken = default) =>
        SendLifecyclePrepareAsync(appId, SuiteMethods.LifecyclePrepareRestore, reason, cancellationToken);

    public void BroadcastAppearanceSnapshot()
    {
        var snapshot = _timeAndWeatherGateway.BuildAppearanceSnapshot();
        foreach (var session in _sessionsByConnectionId.Values)
        {
            if (session.AppId is not null && session.Connection.IsConnected)
            {
                session.Connection.TryNotifyCoalesced(
                    SuiteNotifications.AppearanceChanged,
                    SuiteNotifications.AppearanceChanged,
                    snapshot);
            }
        }
    }

    public void BroadcastLessonsSnapshot()
    {
        var snapshot = _lessonsGateway.BuildCurrentLessonsSnapshot();
        foreach (var session in _sessionsByConnectionId.Values)
        {
            if (session.AppId is not null && session.Connection.IsConnected)
            {
                session.Connection.TryNotifyCoalesced(
                    SuiteNotifications.LessonsStateChanged,
                    SuiteNotifications.LessonsStateChanged,
                    snapshot);
            }
        }
    }

    public void NotifyHostWindowStateChanged(
        nint islandHwnd,
        bool isIslandVisible,
        bool isIslandTopmost,
        bool isNotificationActive,
        nint topmostEffectHwnd,
        bool isEffectVisible)
    {
        ZOrderCoordinator.UpdateHostWindowState(
            islandHwnd,
            isIslandVisible,
            isIslandTopmost,
            isNotificationActive,
            topmostEffectHwnd,
            isEffectVisible);
    }

    private void StartLegacyCompatEndpoint()
    {
        if (Interlocked.Exchange(ref _legacyIpcStarted, 1) != 0)
        {
            return;
        }

        try
        {
            _legacyIpcService.IpcProvider.StartServer();
            _legacyIpcService.JsonRoutedProvider.StartServer();
            _logger.LogInformation("Fabric Bus 上游兼容通道（ClassIsland.IPC.v2.Server）已启动。");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "启动上游兼容 IPC 通道失败。");
        }
    }

    private async Task RunAcceptLoopAsync(ISuiteServerTransport transport, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var accepted = await transport.AcceptAsync(cancellationToken).ConfigureAwait(false);
                var connection = new SuiteJsonRpcConnection(
                    accepted.Stream,
                    requestIdPrefix: "h",
                    HandleIncomingRequestAsync,
                    HandleIncomingNotificationAsync,
                    _wireTrace);

                var session = new ConnectedPeerSession
                {
                    Connection = connection,
                    Identity = accepted.Identity
                };

                _sessionsByConnectionId[connection.ConnectionId] = session;
                connection.Disconnected += OnConnectionDisconnected;
                connection.Start();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Fabric Bus 接受连接时发生异常，稍后继续监听。");
                try
                {
                    await Task.Delay(200, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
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
        if (!_sessionsByConnectionId.TryGetValue(connection.ConnectionId, out var session))
        {
            throw new SuiteRpcException(SuiteErrorCodes.UnauthorizedPeer, "会话已失效。");
        }

        switch (method)
        {
            case SuiteMethods.SuiteHello:
                return SuiteJsonSerializer.SerializeToElement(await HandleHelloAsync(session, parameters).ConfigureAwait(false));

            case SuiteMethods.SuitePing:
                return SuiteJsonSerializer.SerializeToElement(new SuitePingResponse(DateTimeOffset.UtcNow));

            case SuiteMethods.SuiteAuthenticateWriter:
                return SuiteJsonSerializer.SerializeToElement(HandleWriterAuth(session, parameters));

            case SuiteMethods.SuiteListPeers:
                await RefreshRegistryCacheAsync(cancellationToken).ConfigureAwait(false);
                return SuiteJsonSerializer.SerializeToElement(GetPeersSnapshot());

            case SuiteMethods.SuiteInvokeByCapability:
                return SuiteJsonSerializer.SerializeToElement(
                    await HandleInvokeByCapabilityAsync(parameters, cancellationToken).ConfigureAwait(false));

            case SuiteMethods.ZOrderRegisterWindow:
            {
                EnsureHelloCompleted(session);
                var req = SuiteJsonSerializer.Deserialize<SuiteZOrderRegisterRequest>(parameters)
                    ?? throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "缺少 zorder.registerWindow 参数。");
                var placement = ZOrderCoordinator.RegisterWindow(connection.ConnectionId, session.AppId!, req);
                return SuiteJsonSerializer.SerializeToElement(placement);
            }

            case SuiteMethods.ZOrderUpdateWindow:
            {
                EnsureHelloCompleted(session);
                var req = SuiteJsonSerializer.Deserialize<SuiteZOrderUpdateRequest>(parameters)
                    ?? throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "缺少 zorder.updateWindow 参数。");
                var placement = ZOrderCoordinator.UpdateWindow(connection.ConnectionId, session.AppId!, req);
                return SuiteJsonSerializer.SerializeToElement(placement);
            }

            case SuiteMethods.ZOrderUnregisterWindow:
            {
                EnsureHelloCompleted(session);
                var req = SuiteJsonSerializer.Deserialize<SuiteZOrderUnregisterRequest>(parameters)
                    ?? throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "缺少 zorder.unregisterWindow 参数。");
                ZOrderCoordinator.UnregisterWindow(connection.ConnectionId, session.AppId!, req.WindowId);
                return null;
            }
        }

        if (_gatewayRouter.CanHandle(method))
        {
            EnsureHelloCompleted(session);
            var ctx = new SuiteGatewayContext(
                connection,
                session.Identity,
                session.Role,
                session.AppId!,
                method,
                cancellationToken);
            return await _gatewayRouter.DispatchAsync(ctx, parameters).ConfigureAwait(false);
        }

        throw new SuiteRpcException(SuiteErrorCodes.MethodNotFound, $"宿主不支持方法 '{method}'。");
    }

    private ValueTask HandleIncomingNotificationAsync(
        SuiteJsonRpcConnection connection,
        string method,
        JsonElement? parameters,
        CancellationToken cancellationToken)
    {
        return ValueTask.CompletedTask;
    }

    private async Task<SuiteHelloResponse> HandleHelloAsync(ConnectedPeerSession session, JsonElement? parameters)
    {
        var req = SuiteJsonSerializer.Deserialize<SuiteHelloRequest>(parameters)
            ?? throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "缺少 suite.hello 参数。");

        if (req.ProtocolMajor != SuiteProtocolConstants.ProtocolMajor)
        {
            throw new SuiteRpcException(
                SuiteErrorCodes.ProtocolVersionMismatch,
                $"协议主版本不兼容：客户端 {req.ProtocolMajor}，宿主 {SuiteProtocolConstants.ProtocolMajor}。");
        }

        if (string.IsNullOrWhiteSpace(req.AppId))
        {
            throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "AppId 不能为空。");
        }

        var appId = req.AppId.Trim();
        session.AppId = appId;
        session.DisplayName = string.IsNullOrWhiteSpace(req.DisplayName) ? appId : req.DisplayName.Trim();
        session.AppVersion = req.AppVersion;
        session.DataDirectory = req.DataDirectory;
        session.SettingsSchemaHash = req.SettingsSchemaHash;
        session.Capabilities = req.Capabilities ?? [];
        session.Connection.PeerAppId = appId;

        session.States.Clear();
        if (req.CurrentStates is not null)
        {
            foreach (var (k, v) in req.CurrentStates)
            {
                session.States[k] = v;
            }
        }

        // CAS 抢占驱逐：若同 AppId 存在尚未检测断连的旧连接，立即原子接管并驱逐旧连接防止幽灵窗口残留。
        ConnectedPeerSession? evicted = null;
        _sessionsByAppId.AddOrUpdate(
            appId,
            session,
            (_, existing) =>
            {
                if (!ReferenceEquals(existing, session))
                {
                    evicted = existing;
                }

                return session;
            });

        if (evicted is not null)
        {
            _logger.LogInformation("套件 {AppId} 建立新连接（{NewConn}），正在驱逐陈旧会话（{OldConn}）。",
                appId, session.Connection.ConnectionId, evicted.Connection.ConnectionId);
            ZOrderCoordinator.RemoveWindowsForConnection(evicted.Connection.ConnectionId);
            _ = evicted.Connection.DisposeAsync();
        }

        ZOrderCoordinator.ReplacePeerWindowsForConnection(
            session.Connection.ConnectionId,
            appId,
            req.ActiveWindows ?? []);

        _logger.LogInformation("套件 {AppId} ({Version}, PID={Pid}) 已接入 Fabric Bus。",
            appId, req.AppVersion, session.Identity.ProcessId);

        await RefreshRegistryCacheAsync().ConfigureAwait(false);
        BroadcastPeersChanged();
        _rulesetService.NotifyStatusChanged();

        return new SuiteHelloResponse(
            ProtocolMajor: SuiteProtocolConstants.ProtocolMajor,
            ProtocolMinor: SuiteProtocolConstants.ProtocolMinor,
            SupportedFeatures: SuiteProtocolConstants.HostDefaultFeatures,
            HostVersion: App.AppVersion,
            HostHasUIAccess: HostHasUIAccess,
            Appearance: _timeAndWeatherGateway.BuildAppearanceSnapshot(),
            Island: ZOrderCoordinator.BuildIslandBoundsSnapshot(),
            Lessons: _lessonsGateway.BuildCurrentLessonsSnapshot(),
            Peers: GetPeersSnapshot());
    }

    private SuiteWriterAuthResponse HandleWriterAuth(ConnectedPeerSession session, JsonElement? parameters)
    {
        var req = SuiteJsonSerializer.Deserialize<SuiteWriterAuthRequest>(parameters)
            ?? throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "缺少令牌认证参数。");

        if (string.IsNullOrWhiteSpace(req.Token))
        {
            throw new SuiteRpcException(SuiteErrorCodes.UnauthorizedPeer, "写入通道令牌无效。");
        }

        var expectedBytes = Encoding.ASCII.GetBytes(WriterSessionToken);
        var providedBytes = Encoding.UTF8.GetBytes(req.Token.Trim());
        if (providedBytes.Length != expectedBytes.Length ||
            !CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes))
        {
            throw new SuiteRpcException(SuiteErrorCodes.UnauthorizedPeer, "写入通道令牌校验失败。");
        }

        session.Role = SuiteConnectionRole.AuthorizedWriter;
        return new SuiteWriterAuthResponse(true, session.Role);
    }

    private async Task<SuiteInvokeByCapabilityResponse> HandleInvokeByCapabilityAsync(
        JsonElement? parameters,
        CancellationToken cancellationToken)
    {
        var req = SuiteJsonSerializer.Deserialize<SuiteInvokeByCapabilityRequest>(parameters)
            ?? throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "缺少 suite.invokeByCapability 参数。");

        if (string.IsNullOrWhiteSpace(req.CapabilityId))
        {
            throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "CapabilityId 不能为空。");
        }

        foreach (var (appId, session) in _sessionsByAppId)
        {
            if (!session.Connection.IsConnected)
            {
                continue;
            }

            if (session.Capabilities.Any(c => string.Equals(c.Id, req.CapabilityId, StringComparison.OrdinalIgnoreCase)))
            {
                var actionRes = await InvokePeerActionAsync(
                    appId,
                    new SuiteActionInvokeRequest(req.CapabilityId, req.ArgsJson, false, req.TimeoutMs),
                    cancellationToken).ConfigureAwait(false);
                return new SuiteInvokeByCapabilityResponse(actionRes.Succeeded, appId, actionRes.ResultJson, actionRes.Error);
            }
        }

        if (!req.AllowColdLaunch)
        {
            throw new SuiteRpcException(
                SuiteErrorCodes.PeerUnavailable,
                $"未找到提供能力 '{req.CapabilityId}' 的在线套件。");
        }

        // 离线按需冷拉起：从 registry.json 查询并按声明参数启动目标套件。
        var registry = await _registryStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        var matched = registry.Suites.Values.FirstOrDefault(e =>
            e.ProvidedCapabilities.Any(c => string.Equals(c, req.CapabilityId, StringComparison.OrdinalIgnoreCase)));
        if (matched is null || string.IsNullOrWhiteSpace(matched.ExecutablePath) || !File.Exists(matched.ExecutablePath))
        {
            throw new SuiteRpcException(
                SuiteErrorCodes.PeerUnavailable,
                $"未安装提供能力 '{req.CapabilityId}' 的套件。");
        }

        var args = matched.QuickLaunchArgs is not null &&
                   matched.QuickLaunchArgs.TryGetValue(req.CapabilityId, out var template)
            ? template
            : string.Empty;

        Process.Start(new ProcessStartInfo
        {
            FileName = matched.ExecutablePath,
            Arguments = args,
            UseShellExecute = true,
            WorkingDirectory = matched.InstallDir
        });

        return new SuiteInvokeByCapabilityResponse(true, matched.AppId);
    }

    private void OnConnectionDisconnected(SuiteJsonRpcConnection connection, Exception? ex)
    {
        if (!_sessionsByConnectionId.TryRemove(connection.ConnectionId, out var session))
        {
            return;
        }

        // CAS 校验：仅当该连接仍是当前 AppId 的活跃会话时才移除映射，防止旧连接清理误伤闪电重连的新会话。
        if (session.AppId is { } appId)
        {
            if (_sessionsByAppId.TryGetValue(appId, out var current) && ReferenceEquals(current, session))
            {
                _sessionsByAppId.TryRemove(new KeyValuePair<string, ConnectedPeerSession>(appId, session));
            }
        }

        ZOrderCoordinator.RemoveWindowsForConnection(connection.ConnectionId);
        BroadcastPeersChanged();
        _rulesetService.NotifyStatusChanged();
        _logger.LogInformation("套件会话已断开：{AppId}（{ConnId}）。", session.AppId ?? "<unidentified>", connection.ConnectionId);
    }

    private void OnPeerAutomationEvent(string appId, string eventId, string? payloadJson)
    {
        AutomationEventReceived?.Invoke(this, new SuiteAutomationEventReceivedArgs(appId, eventId, payloadJson));
        _signalTriggerHandlerService.EmitSignal($"suite:{appId}:{eventId}", revert: false);
    }

    private void OnPeerAutomationStateReported(
        string connectionId,
        string appId,
        IReadOnlyDictionary<string, string?> states)
    {
        if (!_sessionsByConnectionId.TryGetValue(connectionId, out var session))
        {
            return;
        }

        foreach (var (key, val) in states)
        {
            if (val is null)
            {
                session.States.TryRemove(key, out _);
            }
            else
            {
                session.States[key] = val;
            }
        }

        _rulesetService.NotifyStatusChanged();
    }

    private async Task<SuiteLifecyclePrepareResponse?> SendLifecyclePrepareAsync(
        string appId,
        string method,
        string reason,
        CancellationToken cancellationToken)
    {
        if (!_sessionsByAppId.TryGetValue(appId, out var session) || !session.Connection.IsConnected)
        {
            return null;
        }

        return await session.Connection.InvokeAsync<SuiteLifecyclePrepareRequest, SuiteLifecyclePrepareResponse>(
            method,
            new SuiteLifecyclePrepareRequest(reason, (int)SuiteProtocolConstants.LifecycleRpcTimeout.TotalMilliseconds),
            SuiteProtocolConstants.LifecycleRpcTimeout,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<string?> ResolvePeerDataDirectoryAsync(string appId, CancellationToken cancellationToken)
    {
        await RefreshRegistryCacheAsync(cancellationToken).ConfigureAwait(false);
        return _cachedRegistry.Suites.TryGetValue(appId, out var entry) ? entry.DataDir : null;
    }

    private async Task RefreshRegistryCacheAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _cachedRegistry = await _registryStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "刷新套件注册表缓存失败。");
        }
    }

    private void BroadcastPeersChanged()
    {
        var peers = GetPeersSnapshot();
        PeersChanged?.Invoke(this, peers);
        foreach (var session in _sessionsByConnectionId.Values)
        {
            if (session.AppId is not null && session.Connection.IsConnected)
            {
                session.Connection.TryNotifyCoalesced(
                    SuiteNotifications.PeersChanged,
                    SuiteNotifications.PeersChanged,
                    peers);
            }
        }
    }

    private void SubscribeHostSignals()
    {
        _themeService.ThemeUpdated += OnThemeUpdated;
        _settingsService.Settings.PropertyChanged += OnSettingsPropertyChanged;
        _lessonsService.CurrentTimeStateChanged += OnLessonsChanged;
        _lessonsService.OnClass += OnLessonsChanged;
        _lessonsService.OnBreakingTime += OnLessonsChanged;
        _lessonsService.OnAfterSchool += OnLessonsChanged;
    }

    private void UnsubscribeHostSignals()
    {
        _themeService.ThemeUpdated -= OnThemeUpdated;
        _settingsService.Settings.PropertyChanged -= OnSettingsPropertyChanged;
        _lessonsService.CurrentTimeStateChanged -= OnLessonsChanged;
        _lessonsService.OnClass -= OnLessonsChanged;
        _lessonsService.OnBreakingTime -= OnLessonsChanged;
        _lessonsService.OnAfterSchool -= OnLessonsChanged;
    }

    private void OnThemeUpdated(object? sender, ThemeUpdatedEventArgs e) => BroadcastAppearanceSnapshot();

    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(Models.Settings.LanguageCode)
            or nameof(Models.Settings.Theme)
            or nameof(Models.Settings.PrimaryColor))
        {
            BroadcastAppearanceSnapshot();
        }
        else if (e.PropertyName == nameof(Models.Settings.SuiteIslandOverlayPolicy))
        {
            ZOrderCoordinator.OverlayPolicy = MapOverlayPolicy(_settingsService.Settings.SuiteIslandOverlayPolicy);
        }
    }

    private static SuiteIslandOverlayPolicy MapOverlayPolicy(int value) => value switch
    {
        1 => SuiteIslandOverlayPolicy.AboveAnnotationOnly,
        2 => SuiteIslandOverlayPolicy.BelowCanvas,
        _ => SuiteIslandOverlayPolicy.AlwaysOnTop
    };

    private static string ExpandQuickLaunchArgs(string template, string? argsJson)
    {
        if (string.IsNullOrWhiteSpace(template) || string.IsNullOrWhiteSpace(argsJson))
        {
            return template;
        }

        try
        {
            using var doc = JsonDocument.Parse(argsJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return template;
            }

            var expanded = template;
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                var placeholder = "{" + prop.Name + "}";
                if (!expanded.Contains(placeholder, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var rawVal = prop.Value.ValueKind == JsonValueKind.String
                    ? prop.Value.GetString() ?? string.Empty
                    : prop.Value.GetRawText();
                // 仅保留安全的简单参数字符，防止命令行注入。
                var safeVal = new string(rawVal.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.').ToArray());
                expanded = expanded.Replace(placeholder, safeVal, StringComparison.OrdinalIgnoreCase);
            }

            return expanded;
        }
        catch
        {
            return template;
        }
    }

    private void OnLessonsChanged(object? sender, EventArgs e) => BroadcastLessonsSnapshot();

    private bool EvaluateSuiteStateRule(object? rawSettings)
    {
        if (rawSettings is not SuiteStateRuleSettings settings)
        {
            return false;
        }

        var appId = settings.AppId?.Trim();
        var stateKey = settings.StateKey?.Trim();
        if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(stateKey))
        {
            return false;
        }

        var expected = settings.ExpectedValue?.Trim() ?? string.Empty;
        string? actual;
        if (string.Equals(stateKey, SuiteAutomationCatalog.OnlineStateKey, StringComparison.OrdinalIgnoreCase))
        {
            var isOnline = _sessionsByAppId.TryGetValue(appId, out var session) && session.Connection.IsConnected;
            actual = isOnline ? "true" : "false";
        }
        else if (!TryGetPeerState(appId, stateKey, out actual))
        {
            // 对端离线或尚未上报该状态键时，仅在期望值为空或明确判断“不等于”非空值时放行。
            actual = string.Empty;
        }

        var equals = string.Equals(actual ?? string.Empty, expected, StringComparison.OrdinalIgnoreCase);
        return settings.MatchMode == 1 ? !equals : equals;
    }

    private static void EnsureHelloCompleted(ConnectedPeerSession session)
    {
        if (string.IsNullOrWhiteSpace(session.AppId))
        {
            throw new SuiteRpcException(SuiteErrorCodes.InvalidRequest, "请先完成 suite.hello 握手。");
        }
    }

    private async Task ShutdownAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        UnsubscribeHostSignals();
        ZOrderCoordinator.Dispose();

        try
        {
            _stopCts.Cancel();
        }
        catch
        {
            // 忽略关闭取消异常。
        }

        foreach (var session in _sessionsByConnectionId.Values)
        {
            await session.Connection.DisposeAsync().ConfigureAwait(false);
        }

        _sessionsByConnectionId.Clear();
        _sessionsByAppId.Clear();

        if (_transport is not null)
        {
            await _transport.DisposeAsync().ConfigureAwait(false);
            _transport = null;
        }

        if (_acceptLoopTask is not null)
        {
            try
            {
                await _acceptLoopTask.WaitAsync(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
            }
            catch
            {
                // 忽略停机超时。
            }
        }

        _stopCts.Dispose();
    }

    public void Dispose()
    {
        _ = ShutdownAsync();
    }
}
