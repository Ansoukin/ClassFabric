using System.Security.Cryptography;
using System.Text;
using ClassIsland.Suite.Protocol.Transport;

namespace ClassIsland.Suite.Protocol;

/// <summary>
/// 本地套件总线共享常量、方法名、错误码与端点解析工具。
/// </summary>
public static class SuiteProtocolConstants
{
    public const int ProtocolMajor = 1;
    public const int ProtocolMinor = 0;
    public const int MaxFrameBytes = 4 * 1024 * 1024;
    public const string PipeNamePrefix = "ClassIsland.Suite.v1";

    public static readonly TimeSpan DefaultRpcTimeout = TimeSpan.FromMilliseconds(2000);
    public static readonly TimeSpan ConfigRpcTimeout = TimeSpan.FromMilliseconds(3000);
    public static readonly TimeSpan LifecycleRpcTimeout = TimeSpan.FromMilliseconds(5000);
    public static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(15);
    public static readonly int MaxMissedHeartbeats = 2;

    public static readonly IReadOnlyList<string> HostDefaultFeatures =
    [
        SuiteFeatures.BidirectionalHello,
        SuiteFeatures.ZeroFlashZOrder,
        SuiteFeatures.HostGatewayV1,
        SuiteFeatures.CoalescedPushes,
        SuiteFeatures.FileLockStorage,
        SuiteFeatures.LegacyIpcBridge
    ];

    public static string GetWindowsPipeName(int? sessionId = null, string? userSid = null)
    {
        var sid = sessionId ?? Environment.ProcessId switch
        {
            _ => System.Diagnostics.Process.GetCurrentProcess().SessionId
        };
        var resolvedUserSid = userSid ?? ResolveCurrentUserSid();
        var hash = ComputeShortHash8(resolvedUserSid);
        return $"{PipeNamePrefix}.{sid}.{hash}";
    }

    public static string GetUnixSocketPath(string? runtimeDir = null, string? userIdentity = null)
    {
        var baseDir = !string.IsNullOrWhiteSpace(runtimeDir)
            ? runtimeDir
            : Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        if (string.IsNullOrWhiteSpace(baseDir))
        {
            baseDir = Path.GetTempPath();
        }

        var id = userIdentity ?? Environment.UserName;
        var hash = ComputeShortHash8(id);
        return Path.Combine(baseDir, $"classisland-suite-v1-{hash}.sock");
    }

    public static string GetDefaultRegistryFilePath()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "ClassIsland", "Suites", "registry.json");
    }

    public static string ResolveCurrentUserSid()
    {
        if (OperatingSystem.IsWindows())
        {
            return WindowsProcessSecurityHelper.InspectCurrentProcess().UserSid;
        }

        return $"{Environment.UserDomainName}\\{Environment.UserName}";
    }

    public static string ComputeShortHash8(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes, 0, 4).ToLowerInvariant();
    }
}

public static class SuiteFeatures
{
    public const string BidirectionalHello = "suite.hello.bidirectional";
    public const string ZeroFlashZOrder = "zorder.zero-flash";
    public const string HostGatewayV1 = "host.gateway.v1";
    public const string CoalescedPushes = "transport.coalescing";
    public const string FileLockStorage = "storage.file-lock";
    public const string LegacyIpcBridge = "compat.legacy-ipc-v2";
}

public static class SuiteMethods
{
    // 生命周期与同侪路由（Peer -> Host）
    public const string SuiteHello = "suite.hello";
    public const string SuitePing = "suite.ping";
    public const string SuiteListPeers = "suite.listPeers";
    public const string SuiteInvokeByCapability = "suite.invokeByCapability";
    public const string SuiteAuthenticateWriter = "suite.auth.elevateWriter";

    // 窗口层级协调（Peer -> Host）
    public const string ZOrderRegisterWindow = "zorder.registerWindow";
    public const string ZOrderUpdateWindow = "zorder.updateWindow";
    public const string ZOrderUnregisterWindow = "zorder.unregisterWindow";

    // 第四代自动化桥接（Peer -> Host）
    public const string AutomationEmitEvent = "automation.emitEvent";
    public const string AutomationReportState = "automation.reportState";

    // 宿主能力网关 Tier 0（只读）
    public const string HostLessonsGetCurrent = "host.lessons.getCurrent";
    public const string HostLessonsGetTodaySchedule = "host.lessons.getTodaySchedule";
    public const string HostLessonsGetScheduleByDate = "host.lessons.getScheduleByDate";
    public const string HostProfileGetSubjects = "host.profile.getSubjects";
    public const string HostProfileGetSummary = "host.profile.getSummary";
    public const string HostTimeGet = "host.time.get";
    public const string HostWeatherGetCurrent = "host.weather.getCurrent";
    public const string HostWeatherGetForecast = "host.weather.getForecast";
    public const string HostAppearanceGet = "host.appearance.get";
    public const string HostWindowGetIslandBounds = "host.window.getIslandBounds";
    public const string HostWindowGetForeground = "host.window.getForeground";
    public const string HostNotificationGetState = "host.notification.getState";
    public const string HostAutomationListWorkflows = "host.automation.listWorkflows";
    public const string HostSystemGetAppInfo = "host.system.getAppInfo";

    // 宿主能力网关 Tier 1（受控交互）
    public const string HostNotify = "host.notify";
    public const string HostSpeechSpeak = "host.speech.speak";
    public const string HostSpeechClear = "host.speech.clear";
    public const string HostAudioPlay = "host.audio.play";
    public const string HostUriNavigate = "host.uri.navigate";
    public const string HostAuthVerify = "host.auth.verify";
    public const string HostAutomationEmitSignal = "host.automation.emitSignal";

    // 宿主能力网关 Tier 2（令牌写通道，预留给 2.1.1.8 MCP）
    public const string HostProfileMutate = "host.profile.mutate";
    public const string HostAutomationRunWorkflow = "host.automation.runWorkflow";

    // 反向 RPC（Host -> Peer）
    public const string ConfigGetSnapshot = "config.getSnapshot";
    public const string ConfigPatch = "config.patch";
    public const string ActionInvoke = "action.invoke";
    public const string BackupPrepare = "backup.prepare";
    public const string LifecyclePrepareUpdate = "lifecycle.prepareUpdate";
    public const string LifecyclePrepareRestore = "lifecycle.prepareRestore";
}

public static class SuiteNotifications
{
    public const string PeersChanged = "suite.peers.changed";
    public const string AppearanceChanged = "appearance.changed";
    public const string IslandBoundsChanged = "island.boundsChanged";
    public const string ZOrderApplyBatch = "zorder.applyBatch";
    public const string LessonsStateChanged = "lessons.stateChanged";
}

public static class SuiteErrorCodes
{
    public const int ParseError = -32700;
    public const int InvalidRequest = -32600;
    public const int MethodNotFound = -32601;
    public const int InvalidParams = -32602;
    public const int InternalError = -32603;

    public const int ProtocolVersionMismatch = -32001;
    public const int UnauthorizedPeer = -32002;
    public const int PeerUnavailable = -32003;
    public const int ConfigRevisionConflict = -32004;
    public const int ConfigValidationFailed = -32005;
    public const int ZOrderBandMismatch = -32006;
    public const int OperationTimeout = -32007;
    public const int BackupBusy = -32008;
    public const int TransactionRollbackFailed = -32009;
    public const int RateLimited = -32010;
    public const int GatewayUnavailable = -32011;
}

public enum SuiteConnectionRole
{
    SuiteReadOnly = 0,
    AuthorizedWriter = 1
}

public enum SuiteGatewayTier
{
    ReadOnly = 0,
    ControlledUi = 1,
    AuthorizedWriter = 2
}
