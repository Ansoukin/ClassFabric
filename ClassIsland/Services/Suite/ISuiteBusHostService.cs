using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ClassIsland.Suite.Protocol.Models;
using ClassIsland.Suite.Protocol.Rpc;

namespace ClassIsland.Services.Suite;

public sealed class SuiteAutomationEventReceivedArgs(string appId, string eventId, string? payloadJson) : EventArgs
{
    public string AppId { get; } = appId;
    public string EventId { get; } = eventId;
    public string? PayloadJson { get; } = payloadJson;
}

/// <summary>
/// Fabric Bus 宿主中枢服务接口，统一托管现代套件通道与上游兼容 IPC 通道。
/// </summary>
public interface ISuiteBusHostService
{
    string EndpointName { get; }
    bool IsRunning { get; }
    bool HostHasUIAccess { get; }
    SuiteWireTraceBuffer WireTrace { get; }
    WindowZOrderCoordinator ZOrderCoordinator { get; }

    event EventHandler<SuiteAutomationEventReceivedArgs>? AutomationEventReceived;
    event EventHandler<IReadOnlyList<SuitePeerAvailability>>? PeersChanged;

    IReadOnlyList<SuitePeerAvailability> GetPeersSnapshot();
    IReadOnlyList<SuiteRegistryEntry> GetRegistryEntriesSnapshot();
    Task<IReadOnlyList<SuiteRegistryEntry>> RefreshRegistryEntriesAsync(CancellationToken cancellationToken = default);
    bool TryGetRegistryEntry(string appId, out SuiteRegistryEntry? entry);
    IReadOnlyList<SuiteCapabilityDescriptor> GetPeerCapabilities(string appId);
    IReadOnlyList<string> GetLegacyIpcPeerNames();
    bool TryGetPeerState(string appId, string stateKey, out string? value);

    Task<bool> LaunchPeerAsync(
        string appId,
        string? arguments = null,
        CancellationToken cancellationToken = default);

    Task<SuiteActionInvokeResponse> InvokePeerActionOrLaunchAsync(
        string appId,
        SuiteActionInvokeRequest request,
        bool allowColdLaunch,
        CancellationToken cancellationToken = default);

    Task<SuiteConfigSnapshot?> GetPeerConfigSnapshotAsync(
        string appId,
        IReadOnlyDictionary<string, string>? storageTargets = null,
        CancellationToken cancellationToken = default);

    Task<SuiteConfigPatchResponse?> PatchPeerConfigAsync(
        string appId,
        SuiteConfigPatchRequest request,
        IReadOnlyDictionary<string, string>? storageTargets = null,
        CancellationToken cancellationToken = default);

    Task<SuiteActionInvokeResponse> InvokePeerActionAsync(
        string appId,
        SuiteActionInvokeRequest request,
        CancellationToken cancellationToken = default);

    Task<SuiteBackupPrepareResponse?> PreparePeerBackupAsync(string appId, CancellationToken cancellationToken = default);
    Task<SuiteLifecyclePrepareResponse?> PreparePeerUpdateAsync(string appId, string reason, CancellationToken cancellationToken = default);
    Task<SuiteLifecyclePrepareResponse?> PreparePeerRestoreAsync(string appId, string reason, CancellationToken cancellationToken = default);

    void StartBus();
    void BroadcastAppearanceSnapshot();
    void BroadcastLessonsSnapshot();

    void NotifyHostWindowStateChanged(
        nint islandHwnd,
        bool isIslandVisible,
        bool isIslandTopmost,
        bool isNotificationActive,
        nint topmostEffectHwnd,
        bool isEffectVisible);
}
