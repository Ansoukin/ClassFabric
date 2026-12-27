namespace ClassIsland.Suite.Protocol.Models;

/// <summary>
/// Windows 虚拟屏幕全局物理像素矩形（与 GetWindowRect 对齐）。
/// </summary>
public sealed record SuiteRectPx(int Left, int Top, int Right, int Bottom)
{
    public int Width => Math.Max(0, Right - Left);
    public int Height => Math.Max(0, Bottom - Top);
    public bool IsEmpty => Width <= 0 || Height <= 0;

    public bool Intersects(SuiteRectPx other) =>
        !IsEmpty && !other.IsEmpty &&
        Left < other.Right && Right > other.Left &&
        Top < other.Bottom && Bottom > other.Top;
}

public sealed record SuiteWindowState(
    string WindowId,
    long Hwnd,
    long MonitorHwnd,
    SuiteWindowRole Role,
    bool IsOpaqueFullscreen,
    bool HasUIAccess,
    bool IsVisible,
    SuiteRectPx Bounds);

public sealed record SuiteCapabilityDescriptor(
    string Id,
    string Kind,
    SuiteCapabilityRisk Risk,
    bool SupportsRevert,
    bool SupportsColdLaunch,
    IReadOnlyDictionary<string, string> LocalizedTitle,
    string? ParametersJsonSchema = null);

public sealed record SuiteHelloRequest(
    string AppId,
    string DisplayName,
    string AppVersion,
    int ProtocolMajor,
    int ProtocolMinor,
    IReadOnlyList<string> SupportedFeatures,
    int ProcessId,
    bool HasUIAccess,
    string DataDirectory,
    string SettingsSchemaHash,
    IReadOnlyList<SuiteCapabilityDescriptor> Capabilities,
    IReadOnlyList<SuiteWindowState> ActiveWindows,
    IReadOnlyDictionary<string, string> CurrentStates);

public sealed record SuiteHelloResponse(
    int ProtocolMajor,
    int ProtocolMinor,
    IReadOnlyList<string> SupportedFeatures,
    string HostVersion,
    bool HostHasUIAccess,
    SuiteAppearanceSnapshot Appearance,
    SuiteIslandBoundsSnapshot Island,
    SuiteLessonsSnapshot Lessons,
    IReadOnlyList<SuitePeerAvailability> Peers);

public sealed record SuitePeerAvailability(
    string AppId,
    string DisplayName,
    string Version,
    bool IsInstalled,
    bool IsOnline,
    bool HasUIAccess,
    IReadOnlyList<string> ProvidedCapabilities);

public sealed record SuiteAppearanceSnapshot(
    int ThemeMode,
    bool EffectiveIsDark,
    uint AccentColorArgb,
    string LanguageCode);

public sealed record SuiteIslandBoundsSnapshot(
    long IslandHwnd,
    long MonitorHwnd,
    SuiteRectPx PhysicalRect,
    bool IsVisible,
    bool IsTopmost,
    SuiteIslandOverlayPolicy OverlayPolicy,
    bool ShouldAvoidIslandRect);

public sealed record SuiteLessonsSnapshot(
    int CurrentState,
    string? CurrentSubjectName,
    string? NextSubjectName,
    DateTimeOffset? CurrentStateEndUtc);

public sealed record SuiteZOrderPlacementResult(
    long Epoch,
    long InsertAfterHwnd,
    bool ExpectUIAccessBand);

public sealed record SuiteZOrderBatchDirective(
    long Epoch,
    long AnchorHwnd,
    IReadOnlyList<long> OrderedTargetHwnds,
    bool ExpectUIAccessBand);

public sealed record SuiteZOrderRegisterRequest(
    string WindowId,
    long Hwnd,
    long MonitorHwnd,
    SuiteWindowRole Role,
    bool IsOpaqueFullscreen,
    bool HasUIAccess,
    bool IsVisible,
    SuiteRectPx Bounds);

public sealed record SuiteZOrderUpdateRequest(
    string WindowId,
    long Hwnd,
    long MonitorHwnd,
    SuiteWindowRole Role,
    bool IsOpaqueFullscreen,
    bool HasUIAccess,
    bool IsVisible,
    SuiteRectPx Bounds);

public sealed record SuiteZOrderUnregisterRequest(string WindowId);

public sealed record SuitePingResponse(DateTimeOffset ServerUtc);

public sealed record SuiteWriterAuthRequest(string Token);

public sealed record SuiteWriterAuthResponse(bool Authenticated, SuiteConnectionRole Role);
