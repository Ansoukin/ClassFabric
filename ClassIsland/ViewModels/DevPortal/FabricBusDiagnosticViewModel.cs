using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using ClassIsland.Services;
using ClassIsland.Services.Suite;
using ClassIsland.Suite.Protocol;
using ClassIsland.Suite.Protocol.Client;
using ClassIsland.Suite.Protocol.Models;
using ClassIsland.Suite.Protocol.Rpc;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ClassIsland.ViewModels.DevPortal;

public sealed record FabricBusPeerDisplayItem(
    string AppId,
    string DisplayName,
    string Version,
    bool IsOnline,
    string StatusText,
    string DetailText);

public sealed record FabricBusWireTraceDisplayItem(
    string TimeText,
    string DirectionTag,
    bool IsInbound,
    bool IsError,
    string KindText,
    string PeerText,
    string MethodText,
    string RequestIdText,
    string MetaText,
    string SummaryText,
    string CopyLine)
{
    public bool ShowInboundPill => IsInbound && !IsError;
    public bool ShowOutboundPill => !IsInbound && !IsError;
}

public sealed record FabricBusPlaygroundPreset(
    string Method,
    string Label,
    string DefaultParamsJson);

/// <summary>
/// DevPortal 中 Fabric Bus 诊断工作台视图模型，提供状态 KPI、对端列表、交互调试台与可筛选脱敏抓包流水。
/// </summary>
public partial class FabricBusDiagnosticViewModel : ObservableObject
{
    private static readonly JsonSerializerOptions PrettyJsonOptions = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly ISuiteBusHostService _suiteBusHostService;
    private readonly SettingsService _settingsService;
    private bool _syncingPolicyIndex;
    private long _lastTraceVersion = -1;
    private string _lastTraceFilterKey = string.Empty;
    private string _lastModernPeersSignature = string.Empty;
    private string _lastLegacyPeersSignature = string.Empty;

    public IReadOnlyList<FabricBusPlaygroundPreset> PlaygroundPresets { get; } =
    [
        new(SuiteMethods.HostLessonsGetCurrent, "host.lessons.getCurrent（当前课表状态）", "{}"),
        new(SuiteMethods.HostLessonsGetTodaySchedule, "host.lessons.getTodaySchedule（今日完整课表）", "{}"),
        new(SuiteMethods.HostLessonsGetScheduleByDate, "host.lessons.getScheduleByDate（按日期查课表）",
            $$"""{"dateIso":"{{DateTime.Today:yyyy-MM-dd}}"}"""),
        new(SuiteMethods.HostProfileGetSubjects, "host.profile.getSubjects（档案科目列表）", "{}"),
        new(SuiteMethods.HostProfileGetSummary, "host.profile.getSummary（档案摘要）", "{}"),
        new(SuiteMethods.HostTimeGet, "host.time.get（精准打铃校时）", "{}"),
        new(SuiteMethods.HostWeatherGetCurrent, "host.weather.getCurrent（实时天气快照）", "{}"),
        new(SuiteMethods.HostWeatherGetForecast, "host.weather.getForecast（天气预报与预警）", "{}"),
        new(SuiteMethods.HostAppearanceGet, "host.appearance.get（外观与多语言快照）", "{}"),
        new(SuiteMethods.HostWindowGetIslandBounds, "host.window.getIslandBounds（岛条物理坐标）", "{}"),
        new(SuiteMethods.HostWindowGetForeground, "host.window.getForeground（当前前台窗口）", "{}"),
        new(SuiteMethods.HostNotificationGetState, "host.notification.getState（提醒播放状态）", "{}"),
        new(SuiteMethods.HostAutomationListWorkflows, "host.automation.listWorkflows（自动化工作流清单）", "{}"),
        new(SuiteMethods.HostSystemGetAppInfo, "host.system.getAppInfo（宿主运行环境信息）", "{}"),
        new(SuiteMethods.HostNotify, "host.notify（发送测试提醒）",
            """{"title":"Fabric Bus 网关测试","message":"来自 DevPortal 调试台的实时提醒测试","durationMs":3500}"""),
        new(SuiteMethods.HostSpeechSpeak, "host.speech.speak（语音播报测试）",
            """{"text":"Fabric Bus 语音网关测试成功"}"""),
        new(SuiteMethods.HostSpeechClear, "host.speech.clear（清空语音播报队列）", "{}"),
        new(SuiteMethods.HostUriNavigate, "host.uri.navigate（内部 URI 导航）",
            """{"uri":"classisland://app/settings/notification"}"""),
        new(SuiteMethods.HostAutomationEmitSignal, "host.automation.emitSignal（广播自动化信号）",
            """{"signalName":"devportal.test","isRevert":false}"""),
        new(SuiteMethods.SuiteListPeers, "suite.listPeers（同侪能力目录）", "{}"),
        new(SuiteMethods.HostProfileMutate, "host.profile.mutate（验证 -32002 只读拦截）", "{}")
    ];

    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private string _runningStatusText = "未启动";
    [ObservableProperty] private string _endpointName = "(未监听)";
    [ObservableProperty] private string _uiAccessText = "标准权限";
    [ObservableProperty] private string _islandBoundsText = "未获取";
    [ObservableProperty] private int _selectedOverlayPolicyIndex;
    [ObservableProperty] private bool _autoRefreshEnabled = true;

    [ObservableProperty] private string _selfTestStatus = "就绪：可点击上方「环回自检」验证管道、网关与权限拦截。";
    [ObservableProperty] private bool _isSelfTestRunning;

    [ObservableProperty] private ObservableCollection<FabricBusPeerDisplayItem> _modernPeers = [];
    [ObservableProperty] private ObservableCollection<string> _legacyPeers = [];
    [ObservableProperty] private bool _hasModernPeers;
    [ObservableProperty] private bool _hasLegacyPeers;

    [ObservableProperty] private FabricBusPlaygroundPreset? _selectedPreset;
    [ObservableProperty] private string _playgroundParamsJson = "{}";
    [ObservableProperty] private string _playgroundResultJson = "// 选择上方方法后点击「发送调用」，此处将显示格式化 JSON 响应或错误码。";
    [ObservableProperty] private string _playgroundElapsedText = string.Empty;
    [ObservableProperty] private bool _isPlaygroundRunning;

    [ObservableProperty] private string _traceFilterText = string.Empty;
    [ObservableProperty] private bool _showErrorsOnly;
    [ObservableProperty] private string _traceCountText = "0 / 200 条";
    [ObservableProperty] private string _copyFeedbackText = string.Empty;
    [ObservableProperty] private ObservableCollection<FabricBusWireTraceDisplayItem> _filteredTraces = [];
    [ObservableProperty] private bool _hasFilteredTraces;

    public FabricBusDiagnosticViewModel(
        ISuiteBusHostService suiteBusHostService,
        SettingsService settingsService)
    {
        _suiteBusHostService = suiteBusHostService;
        _settingsService = settingsService;
        SelectedPreset = PlaygroundPresets[0];
        Refresh();
    }

    partial void OnSelectedPresetChanged(FabricBusPlaygroundPreset? value)
    {
        if (value is not null)
        {
            PlaygroundParamsJson = value.DefaultParamsJson;
        }
    }

    partial void OnSelectedOverlayPolicyIndexChanged(int value)
    {
        if (_syncingPolicyIndex)
        {
            return;
        }

        _settingsService.Settings.SuiteIslandOverlayPolicy = Math.Clamp(value, 0, 2);
        var policy = value switch
        {
            1 => SuiteIslandOverlayPolicy.AboveAnnotationOnly,
            2 => SuiteIslandOverlayPolicy.BelowCanvas,
            _ => SuiteIslandOverlayPolicy.AlwaysOnTop
        };
        _suiteBusHostService.ZOrderCoordinator.OverlayPolicy = policy;
        Refresh();
    }

    partial void OnTraceFilterTextChanged(string value) => RebuildTraceView();

    partial void OnShowErrorsOnlyChanged(bool value) => RebuildTraceView();

    [RelayCommand]
    public void Refresh()
    {
        IsRunning = _suiteBusHostService.IsRunning;
        RunningStatusText = IsRunning ? "运行中" : "未启动";
        EndpointName = string.IsNullOrWhiteSpace(_suiteBusHostService.EndpointName)
            ? "(未监听)"
            : _suiteBusHostService.EndpointName;
        UiAccessText = _suiteBusHostService.HostHasUIAccess ? "UIAccess 增强" : "标准权限";

        var bounds = _suiteBusHostService.ZOrderCoordinator.BuildIslandBoundsSnapshot();
        var topText = bounds.IsTopmost ? "置顶" : "置底/非置顶";
        IslandBoundsText = bounds.IslandHwnd == 0
            ? "等待主窗口句柄"
            : $"0x{bounds.IslandHwnd:X} · ({bounds.PhysicalRect.Left},{bounds.PhysicalRect.Top}) {bounds.PhysicalRect.Width}×{bounds.PhysicalRect.Height} · {topText}";

        _syncingPolicyIndex = true;
        try
        {
            SelectedOverlayPolicyIndex = (int)bounds.OverlayPolicy;
        }
        finally
        {
            _syncingPolicyIndex = false;
        }

        var peersSnapshot = _suiteBusHostService.GetPeersSnapshot();
        var modernSig = string.Join('|', peersSnapshot.Select(p =>
            $"{p.AppId}:{p.Version}:{p.IsOnline}:{p.IsInstalled}:{p.HasUIAccess}:{p.ProvidedCapabilities.Count}"));
        if (!string.Equals(modernSig, _lastModernPeersSignature, StringComparison.Ordinal))
        {
            _lastModernPeersSignature = modernSig;
            ModernPeers.Clear();
            foreach (var peer in peersSnapshot)
            {
                var status = peer.IsOnline ? "在线" : (peer.IsInstalled ? "离线" : "缺失");
                var detail = $"v{peer.Version} · 能力 {peer.ProvidedCapabilities.Count} 项 · UIAccess={peer.HasUIAccess}";
                ModernPeers.Add(new FabricBusPeerDisplayItem(
                    peer.AppId,
                    peer.DisplayName,
                    peer.Version,
                    peer.IsOnline,
                    status,
                    detail));
            }
            HasModernPeers = ModernPeers.Count > 0;
        }

        var legacySnapshot = _suiteBusHostService.GetLegacyIpcPeerNames();
        var legacySig = string.Join('|', legacySnapshot);
        if (!string.Equals(legacySig, _lastLegacyPeersSignature, StringComparison.Ordinal))
        {
            _lastLegacyPeersSignature = legacySig;
            LegacyPeers.Clear();
            foreach (var legacyName in legacySnapshot)
            {
                LegacyPeers.Add(legacyName);
            }
            HasLegacyPeers = LegacyPeers.Count > 0;
        }

        RebuildTraceView();
    }

    [RelayCommand]
    private void ClearTraces()
    {
        _suiteBusHostService.WireTrace.Clear();
        RebuildTraceView();
    }

    [RelayCommand]
    private async Task RunSelfTestAsync()
    {
        if (IsSelfTestRunning)
        {
            return;
        }

        if (!_suiteBusHostService.IsRunning)
        {
            SelfTestStatus = "Fabric Bus 当前未运行，无法执行自检。";
            return;
        }

        IsSelfTestRunning = true;
        SelfTestStatus = "正在执行本地环回自检...";
        var sw = Stopwatch.StartNew();
        try
        {
            await using var client = new SuiteBusClient(new SuiteClientOptions
            {
                AppId = "devportal.selftest",
                DisplayName = "DevPortal 环回探针",
                AppVersion = App.AppVersion,
                DataDirectory = Path.GetTempPath(),
                EndpointOverride = _suiteBusHostService.EndpointName
            });

            var hello = await client.ConnectOnceAsync(TimeSpan.FromSeconds(2));
            var time = await client.GetExactTimeAsync();
            var subjects = await client.GetSubjectsAsync();
            var notify = await client.NotifyHostAsync(new SuiteNotifyRequest(
                Title: "Fabric Bus 环回自检通过",
                Message: $"科目 {subjects?.Count ?? 0} 个 · 校时 {time?.LocalTime:HH:mm:ss}",
                DurationMs: 3500));

            var writeBlocked = false;
            try
            {
                await client.InvokeAsync<object, object>(SuiteMethods.HostProfileMutate, null);
            }
            catch (SuiteRpcException ex) when (ex.Code == SuiteErrorCodes.UnauthorizedPeer)
            {
                writeBlocked = true;
            }

            sw.Stop();
            SelfTestStatus =
                $"通过（{sw.ElapsedMilliseconds}ms）· 协议 v{hello.ProtocolMajor}.{hello.ProtocolMinor} · 科目 {subjects?.Count ?? 0} 个 · 校时 {time?.LocalTime:HH:mm:ss} · 提醒投递={notify?.Accepted} · 只读拦截(-32002)={writeBlocked}";
        }
        catch (Exception ex)
        {
            sw.Stop();
            SelfTestStatus = $"自检失败（{sw.ElapsedMilliseconds}ms）：{ex.Message}";
        }
        finally
        {
            IsSelfTestRunning = false;
            Refresh();
        }
    }

    [RelayCommand]
    private async Task SendPlaygroundRequestAsync()
    {
        if (IsPlaygroundRunning || SelectedPreset is null)
        {
            return;
        }

        if (!_suiteBusHostService.IsRunning)
        {
            PlaygroundResultJson = "// Fabric Bus 当前未运行。";
            return;
        }

        JsonElement? parsedParams = null;
        var rawParams = PlaygroundParamsJson?.Trim();
        if (!string.IsNullOrEmpty(rawParams) && !string.Equals(rawParams, "null", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                using var doc = JsonDocument.Parse(rawParams);
                parsedParams = doc.RootElement.Clone();
            }
            catch (JsonException ex)
            {
                PlaygroundResultJson = $"// JSON 参数格式无效：{ex.Message}";
                return;
            }
        }

        IsPlaygroundRunning = true;
        var sw = Stopwatch.StartNew();
        try
        {
            await using var client = new SuiteBusClient(new SuiteClientOptions
            {
                AppId = "devportal.playground",
                DisplayName = "DevPortal 网关调试台",
                AppVersion = App.AppVersion,
                DataDirectory = Path.GetTempPath(),
                EndpointOverride = _suiteBusHostService.EndpointName
            });

            await client.ConnectOnceAsync(TimeSpan.FromSeconds(2));
            var rawResult = await client.InvokeAsync<JsonElement?, JsonElement?>(SelectedPreset.Method, parsedParams);
            sw.Stop();

            PlaygroundElapsedText = $"HTTP/RPC OK · {sw.ElapsedMilliseconds}ms";
            PlaygroundResultJson = rawResult is null
                ? "null"
                : JsonSerializer.Serialize(rawResult.Value, PrettyJsonOptions);
        }
        catch (SuiteRpcException rpcEx)
        {
            sw.Stop();
            PlaygroundElapsedText = $"RPC Error {rpcEx.Code} · {sw.ElapsedMilliseconds}ms";
            PlaygroundResultJson = JsonSerializer.Serialize(new
            {
                errorCode = rpcEx.Code,
                message = rpcEx.Message
            }, PrettyJsonOptions);
        }
        catch (Exception ex)
        {
            sw.Stop();
            PlaygroundElapsedText = $"异常 · {sw.ElapsedMilliseconds}ms";
            PlaygroundResultJson = $"// 调用失败：{ex.Message}";
        }
        finally
        {
            IsPlaygroundRunning = false;
            Refresh();
        }
    }

    public string BuildAllTracesCopyText()
    {
        var sb = new StringBuilder();
        foreach (var item in FilteredTraces)
        {
            sb.AppendLine(item.CopyLine);
        }

        return sb.ToString();
    }

    private void RebuildTraceView()
    {
        var currentVersion = _suiteBusHostService.WireTrace.Version;
        var filter = TraceFilterText?.Trim() ?? string.Empty;
        var filterKey = $"{ShowErrorsOnly}:{filter}";

        // 无新报文且筛选条件未变时跳过重绘，消除 1s 自动刷新导致的列表闪烁与滚动复位。
        if (currentVersion == _lastTraceVersion &&
            string.Equals(filterKey, _lastTraceFilterKey, StringComparison.Ordinal))
        {
            return;
        }

        _lastTraceVersion = currentVersion;
        _lastTraceFilterKey = filterKey;

        var all = _suiteBusHostService.WireTrace.Snapshot();
        var hasFilter = filter.Length > 0;

        FilteredTraces.Clear();
        for (var i = all.Count - 1; i >= 0; i--)
        {
            var e = all[i];
            var isError = e.ErrorCode is not null;
            if (ShowErrorsOnly && !isError)
            {
                continue;
            }

            var peer = string.IsNullOrEmpty(e.PeerAppId) ? e.ConnectionId : e.PeerAppId;
            var method = e.Method ?? "-";
            if (hasFilter &&
                !method.Contains(filter!, StringComparison.OrdinalIgnoreCase) &&
                !peer.Contains(filter!, StringComparison.OrdinalIgnoreCase) &&
                !e.Summary.Contains(filter!, StringComparison.OrdinalIgnoreCase) &&
                !(e.ErrorCode?.ToString().Contains(filter!, StringComparison.OrdinalIgnoreCase) ?? false))
            {
                continue;
            }

            var timeText = e.TimestampUtc.ToLocalTime().ToString("HH:mm:ss.fff");
            var dirTag = string.Equals(e.Direction, "in", StringComparison.OrdinalIgnoreCase) ? "IN" : "OUT";
            var reqId = string.IsNullOrEmpty(e.RequestId) ? "-" : e.RequestId;
            var metaParts = new List<string>(3) { $"{e.PayloadBytes}B" };
            if (e.DurationMs is { } ms)
            {
                metaParts.Add($"{ms:0.0}ms");
            }

            if (e.ErrorCode is { } code)
            {
                metaParts.Add($"err {code}");
            }

            var meta = string.Join(" · ", metaParts);
            var copyLine = $"[{timeText}] {dirTag,-3} {e.Kind,-13} [{peer}] {method} ({reqId}) [{meta}] {e.Summary}";

            FilteredTraces.Add(new FabricBusWireTraceDisplayItem(
                timeText,
                dirTag,
                dirTag == "IN",
                isError,
                e.Kind,
                peer,
                method,
                reqId,
                meta,
                e.Summary,
                copyLine));
        }

        HasFilteredTraces = FilteredTraces.Count > 0;
        TraceCountText = hasFilter || ShowErrorsOnly
            ? $"筛选 {FilteredTraces.Count} / {all.Count} 条"
            : $"{all.Count} / 200 条";
    }
}
