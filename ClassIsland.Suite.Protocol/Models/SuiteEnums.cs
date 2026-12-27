namespace ClassIsland.Suite.Protocol.Models;

/// <summary>
/// 控制主课表岛条与套件画布/工具栏之间的层叠策略。
/// </summary>
public enum SuiteIslandOverlayPolicy
{
    /// <summary>
    /// 课表岛条始终保持在套件浮层与画布上方。
    /// </summary>
    AlwaysOnTop = 0,

    /// <summary>
    /// 透明批注时课表居顶，进入不透明全屏白板或展台时退让。
    /// </summary>
    AboveAnnotationOnly = 1,

    /// <summary>
    /// 套件画布优先居于课表上方（提醒浮层仍保持最高优先级）。
    /// </summary>
    BelowCanvas = 2
}

/// <summary>
/// 窗口层级协调器使用的语义窗口角色。
/// </summary>
public enum SuiteWindowRole
{
    Normal = 0,
    SuiteCanvas = 10,
    SuiteToolbar = 20,
    SuitePopup = 30,
    SuiteUtilityOverlay = 40,
    HostIsland = 50,
    HostNotification = 60
}

/// <summary>
/// 总线暴露能力的风险等级。
/// </summary>
public enum SuiteCapabilityRisk
{
    ReadOnly = 0,
    InvokeUi = 1,
    MutateWithSnapshot = 2,
    Privileged = 3
}

/// <summary>
/// <see cref="Client.SuiteBusClient"/> 的连接状态机状态。
/// </summary>
public enum SuiteClientConnectionState
{
    StandaloneIdle = 0,
    Connecting = 1,
    Handshaking = 2,
    Synchronized = 3,
    Reconnecting = 4,
    GracefulStopping = 5
}
