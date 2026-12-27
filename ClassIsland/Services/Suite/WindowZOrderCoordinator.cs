using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using ClassIsland.Platforms.Abstraction;
using ClassIsland.Platforms.Abstraction.Models;
using ClassIsland.Suite.Protocol;
using ClassIsland.Suite.Protocol.Models;
using ClassIsland.Suite.Protocol.Rpc;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Services.Suite;

/// <summary>
/// 统一窗口层级调度器：
/// 1. 维护宿主岛条（MainWindow）与提醒特效窗（TopmostEffectWindow）的实时状态与置底熔断；
/// 2. 支持零闪压隐藏态登记（zorder.registerWindow 同步返回即时锚点，供对端原子显形）；
/// 3. 按「宿主先落位 -> 伴生端单进程 DeferWindowPos 原子排齐」消除跨进程竞态闪烁。
/// </summary>
public sealed class WindowZOrderCoordinator : IDisposable
{
    private sealed record TrackedPeerWindow(
        string ConnectionId,
        string AppId,
        SuiteWindowState State);

    private const uint MonitorDefaultToNearest = 2;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpNoOwnerZOrder = 0x0200;
    private const uint SwpNoSendChanging = 0x0400;
    private static readonly nint HwndTopMost = new(-1);

    private readonly ILogger<WindowZOrderCoordinator> _logger;
    private readonly object _hostStateLock = new();
    private readonly ConcurrentDictionary<string, TrackedPeerWindow> _peerWindows = new(StringComparer.Ordinal);
    private readonly Func<string, SuiteJsonRpcConnection?> _connectionResolver;

    private long _epoch;
    private nint _islandHwnd;
    private bool _isIslandVisible;
    private bool _isIslandTopmost;
    private bool _isNotificationActive;
    private nint _topmostEffectHwnd;
    private bool _isEffectVisible;
    private SuiteIslandOverlayPolicy _overlayPolicy = SuiteIslandOverlayPolicy.AlwaysOnTop;
    private bool _hostHasUIAccess;
    private int _arbitrationPending;
    private bool _foregroundHooked;
    private int _disposed;

    public bool HostHasUIAccess => _hostHasUIAccess;
    public SuiteIslandOverlayPolicy OverlayPolicy
    {
        get
        {
            lock (_hostStateLock)
            {
                return _overlayPolicy;
            }
        }
        set
        {
            lock (_hostStateLock)
            {
                if (_overlayPolicy == value)
                {
                    return;
                }

                _overlayPolicy = value;
            }

            BroadcastIslandBounds();
            ScheduleArbitration();
        }
    }

    public WindowZOrderCoordinator(
        ILogger<WindowZOrderCoordinator> logger,
        Func<string, SuiteJsonRpcConnection?> connectionResolver)
    {
        _logger = logger;
        _connectionResolver = connectionResolver;
    }

    public void Initialize(bool hostHasUIAccess)
    {
        _hostHasUIAccess = hostHasUIAccess;
        if (!_foregroundHooked)
        {
            try
            {
                PlatformServices.WindowPlatformService.RegisterForegroundWindowChangedEvent(OnForegroundWindowChanged);
                _foregroundHooked = true;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "挂接前台窗口变更钩子失败，将仅依赖显式窗口事件触发层级调度。");
            }
        }
    }

    public void UpdateHostWindowState(
        nint islandHwnd,
        bool isIslandVisible,
        bool isIslandTopmost,
        bool isNotificationActive,
        nint topmostEffectHwnd,
        bool isEffectVisible)
    {
        lock (_hostStateLock)
        {
            _islandHwnd = islandHwnd;
            _isIslandVisible = isIslandVisible;
            _isIslandTopmost = isIslandTopmost;
            _isNotificationActive = isNotificationActive;
            _topmostEffectHwnd = topmostEffectHwnd;
            _isEffectVisible = isEffectVisible;
        }

        BroadcastIslandBounds();
        ScheduleArbitration();
    }

    /// <summary>
    /// 零闪压隐藏态窗口登记：校验 Band 防倒挂后同步返回即时锚点供对端原子显形。
    /// </summary>
    public SuiteZOrderPlacementResult RegisterWindow(
        string connectionId,
        string appId,
        SuiteZOrderRegisterRequest request)
    {
        ValidateBandInvariant(appId, request.HasUIAccess);

        var key = BuildWindowKey(appId, request.WindowId);
        var state = new SuiteWindowState(
            request.WindowId,
            request.Hwnd,
            request.MonitorHwnd,
            request.Role,
            request.IsOpaqueFullscreen,
            request.HasUIAccess,
            request.IsVisible,
            request.Bounds);
        _peerWindows[key] = new TrackedPeerWindow(connectionId, appId, state);

        var epoch = Interlocked.Increment(ref _epoch);
        var anchorHwnd = ComputePeerTopAnchorHwnd();
        if (anchorHwnd != 0)
        {
            EnsureHostAnchorsOnTop();
        }

        // 若该窗口属于点名揭晓等高优浮层，调度一次批量排座确保同进程其余画布顺延退让。
        ScheduleArbitration();
        return new SuiteZOrderPlacementResult(epoch, anchorHwnd, _hostHasUIAccess);
    }

    public SuiteZOrderPlacementResult UpdateWindow(
        string connectionId,
        string appId,
        SuiteZOrderUpdateRequest request)
    {
        ValidateBandInvariant(appId, request.HasUIAccess);

        var key = BuildWindowKey(appId, request.WindowId);
        var state = new SuiteWindowState(
            request.WindowId,
            request.Hwnd,
            request.MonitorHwnd,
            request.Role,
            request.IsOpaqueFullscreen,
            request.HasUIAccess,
            request.IsVisible,
            request.Bounds);
        _peerWindows[key] = new TrackedPeerWindow(connectionId, appId, state);

        var epoch = Interlocked.Increment(ref _epoch);
        var anchorHwnd = ComputePeerTopAnchorHwnd();
        BroadcastIslandBounds();
        ScheduleArbitration();
        return new SuiteZOrderPlacementResult(epoch, anchorHwnd, _hostHasUIAccess);
    }

    public void UnregisterWindow(string connectionId, string appId, string windowId)
    {
        var key = BuildWindowKey(appId, windowId);
        if (_peerWindows.TryGetValue(key, out var existing) &&
            string.Equals(existing.ConnectionId, connectionId, StringComparison.Ordinal))
        {
            _peerWindows.TryRemove(key, out _);
            BroadcastIslandBounds();
            ScheduleArbitration();
        }
    }

    /// <summary>
    /// 握手反向快照回放：一次性导入重连对端的活跃窗口集合，并清理该连接之外的陈旧句柄。
    /// </summary>
    public void ReplacePeerWindowsForConnection(
        string connectionId,
        string appId,
        IReadOnlyList<SuiteWindowState> activeWindows)
    {
        foreach (var kv in _peerWindows)
        {
            if (string.Equals(kv.Value.AppId, appId, StringComparison.OrdinalIgnoreCase))
            {
                _peerWindows.TryRemove(kv.Key, out _);
            }
        }

        foreach (var window in activeWindows)
        {
            if (!_hostHasUIAccess && window.HasUIAccess)
            {
                _logger.LogWarning("对端 {AppId} 窗口 {WindowId} 处于 UIAccess 频段而宿主未启用，已跳过置顶纳管。", appId, window.WindowId);
                continue;
            }

            _peerWindows[BuildWindowKey(appId, window.WindowId)] = new TrackedPeerWindow(connectionId, appId, window);
        }

        BroadcastIslandBounds();
        ScheduleArbitration();
    }

    /// <summary>
    /// 连接断开时的 CAS 安全清理：仅删除属于当前断开 ConnectionId 的窗口，绝不误伤闪电重连的新连接。
    /// </summary>
    public void RemoveWindowsForConnection(string connectionId)
    {
        var removedAny = false;
        foreach (var kv in _peerWindows)
        {
            if (string.Equals(kv.Value.ConnectionId, connectionId, StringComparison.Ordinal))
            {
                if (_peerWindows.TryRemove(kv.Key, out _))
                {
                    removedAny = true;
                }
            }
        }

        if (removedAny)
        {
            BroadcastIslandBounds();
            ScheduleArbitration();
        }
    }

    public SuiteIslandBoundsSnapshot BuildIslandBoundsSnapshot()
    {
        nint islandHwnd;
        bool isVisible;
        bool isTopmost;
        bool isNotificationActive;
        SuiteIslandOverlayPolicy policy;

        lock (_hostStateLock)
        {
            islandHwnd = _islandHwnd;
            isVisible = _isIslandVisible;
            isTopmost = _isIslandTopmost;
            isNotificationActive = _isNotificationActive;
            policy = _overlayPolicy;
        }

        var rect = new SuiteRectPx(0, 0, 0, 0);
        var monitorHwnd = 0L;
        if (OperatingSystem.IsWindows() && islandHwnd != nint.Zero)
        {
            if (GetWindowRect(islandHwnd, out var winRect))
            {
                rect = new SuiteRectPx(winRect.Left, winRect.Top, winRect.Right, winRect.Bottom);
            }

            monitorHwnd = MonitorFromWindow(islandHwnd, MonitorDefaultToNearest).ToInt64();
        }

        var hostShouldBeAboveCanvas = ShouldHostAnchorAbovePeer(isVisible, isTopmost, isNotificationActive, policy);
        var shouldAvoid = hostShouldBeAboveCanvas && !rect.IsEmpty;

        return new SuiteIslandBoundsSnapshot(
            IslandHwnd: islandHwnd.ToInt64(),
            MonitorHwnd: monitorHwnd,
            PhysicalRect: rect,
            IsVisible: isVisible,
            IsTopmost: isTopmost || isNotificationActive,
            OverlayPolicy: policy,
            ShouldAvoidIslandRect: shouldAvoid);
    }

    public void ScheduleArbitration()
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        if (Interlocked.Exchange(ref _arbitrationPending, 1) != 0)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                // 60ms 防抖合并短时间内的连续前台切换与尺寸变更，防止排座风暴。
                await Task.Delay(60).ConfigureAwait(false);
            }
            finally
            {
                Volatile.Write(ref _arbitrationPending, 0);
            }

            ArbitrateNow();
        });
    }

    public void ArbitrateNow()
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        var anchorHwnd = ComputePeerTopAnchorHwnd();

        // 第一步：宿主先在本进程同步落位，保证伴生端拿到的锚点句柄已稳居顶层。
        if (anchorHwnd != 0)
        {
            EnsureHostAnchorsOnTop();
        }

        // 第二步：按对端分组生成从高到低的有序句柄链，下发单帧合并指令由对端用 DeferWindowPos 原子排齐。
        var epoch = Interlocked.Increment(ref _epoch);
        var groupedByConnection = _peerWindows.Values
            .Where(w => w.State.IsVisible && w.State.Hwnd != 0)
            .GroupBy(w => w.ConnectionId, StringComparer.Ordinal);

        foreach (var group in groupedByConnection)
        {
            var connection = _connectionResolver(group.Key);
            if (connection is null || !connection.IsConnected)
            {
                continue;
            }

            var orderedHwnds = group
                .OrderByDescending(w => (int)w.State.Role)
                .ThenBy(w => w.State.WindowId, StringComparer.Ordinal)
                .Select(w => w.State.Hwnd)
                .ToList();

            if (orderedHwnds.Count == 0)
            {
                continue;
            }

            var directive = new SuiteZOrderBatchDirective(
                Epoch: epoch,
                AnchorHwnd: anchorHwnd,
                OrderedTargetHwnds: orderedHwnds,
                ExpectUIAccessBand: _hostHasUIAccess);
            connection.TryNotifyCoalesced(SuiteNotifications.ZOrderApplyBatch, SuiteNotifications.ZOrderApplyBatch, directive);
        }
    }

    private void BroadcastIslandBounds()
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        var snapshot = BuildIslandBoundsSnapshot();
        var activeConnectionIds = _peerWindows.Values
            .Select(w => w.ConnectionId)
            .Distinct(StringComparer.Ordinal);

        foreach (var connId in activeConnectionIds)
        {
            var connection = _connectionResolver(connId);
            if (connection is { IsConnected: true })
            {
                connection.TryNotifyCoalesced(SuiteNotifications.IslandBoundsChanged, SuiteNotifications.IslandBoundsChanged, snapshot);
            }
        }
    }

    private long ComputePeerTopAnchorHwnd()
    {
        nint islandHwnd;
        bool isVisible;
        bool isTopmost;
        bool isNotificationActive;
        nint effectHwnd;
        bool isEffectVisible;
        SuiteIslandOverlayPolicy policy;

        lock (_hostStateLock)
        {
            islandHwnd = _islandHwnd;
            isVisible = _isIslandVisible;
            isTopmost = _isIslandTopmost;
            isNotificationActive = _isNotificationActive;
            effectHwnd = _topmostEffectHwnd;
            isEffectVisible = _isEffectVisible;
            policy = _overlayPolicy;
        }

        // 提醒展示期间（MainWindow 临时置顶或 TopmostEffectWindow 可见），提醒层始终以最高优 HostNotification 锚定。
        if (isNotificationActive || isEffectVisible)
        {
            if (islandHwnd != nint.Zero && (isVisible || isNotificationActive))
            {
                return islandHwnd.ToInt64();
            }

            if (effectHwnd != nint.Zero && isEffectVisible)
            {
                return effectHwnd.ToInt64();
            }
        }

        // 置底模式熔断：宿主岛条未置顶或不可见时返回 0（HWND_TOPMOST），绝不把伴生窗口拖沉底。
        if (!ShouldHostAnchorAbovePeer(isVisible, isTopmost, isNotificationActive, policy))
        {
            return 0;
        }

        return islandHwnd.ToInt64();
    }

    private bool ShouldHostAnchorAbovePeer(
        bool isVisible,
        bool isTopmost,
        bool isNotificationActive,
        SuiteIslandOverlayPolicy policy)
    {
        if (isNotificationActive)
        {
            return true;
        }

        if (!isVisible || !isTopmost)
        {
            return false;
        }

        return policy switch
        {
            SuiteIslandOverlayPolicy.AlwaysOnTop => true,
            SuiteIslandOverlayPolicy.AboveAnnotationOnly => !HasOpaqueFullscreenPeerCanvas(),
            SuiteIslandOverlayPolicy.BelowCanvas => false,
            _ => true
        };
    }

    private bool HasOpaqueFullscreenPeerCanvas()
    {
        foreach (var item in _peerWindows.Values)
        {
            if (item.State.IsVisible &&
                item.State.Role == SuiteWindowRole.SuiteCanvas &&
                item.State.IsOpaqueFullscreen)
            {
                return true;
            }
        }

        return false;
    }

    private void EnsureHostAnchorsOnTop()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        nint islandHwnd;
        bool isIslandVisible;
        bool isIslandTopmost;
        bool isNotificationActive;
        nint effectHwnd;
        bool isEffectVisible;

        lock (_hostStateLock)
        {
            islandHwnd = _islandHwnd;
            isIslandVisible = _isIslandVisible;
            isIslandTopmost = _isIslandTopmost;
            isNotificationActive = _isNotificationActive;
            effectHwnd = _topmostEffectHwnd;
            isEffectVisible = _isEffectVisible;
        }

        const uint flags = SwpNoSize | SwpNoMove | SwpNoActivate | SwpNoSendChanging | SwpNoOwnerZOrder;
        if (effectHwnd != nint.Zero && isEffectVisible)
        {
            SetWindowPos(effectHwnd, HwndTopMost, 0, 0, 0, 0, flags);
        }

        if (islandHwnd != nint.Zero && (isNotificationActive || (isIslandVisible && isIslandTopmost)))
        {
            var insertAfter = effectHwnd != nint.Zero && isEffectVisible ? effectHwnd : HwndTopMost;
            SetWindowPos(islandHwnd, insertAfter, 0, 0, 0, 0, flags);
        }
    }

    private void ValidateBandInvariant(string appId, bool peerHasUIAccess)
    {
        // 防 Band 倒挂不变量：禁止宿主处于普通桌面层而伴生软件独占 UIAccess 层强压课表。
        if (!_hostHasUIAccess && peerHasUIAccess)
        {
            throw new SuiteRpcException(
                SuiteErrorCodes.ZOrderBandMismatch,
                $"宿主未启用 UIAccess 增强置顶，拒绝伴生套件 '{appId}' 在 UIAccess 频段注册置顶窗口。");
        }
    }

    private void OnForegroundWindowChanged(object? sender, ForegroundWindowChangedEventArgs e)
    {
        if (_peerWindows.IsEmpty)
        {
            return;
        }

        ScheduleArbitration();
    }

    private static string BuildWindowKey(string appId, string windowId) => $"{appId}:{windowId}";

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        if (_foregroundHooked)
        {
            try
            {
                PlatformServices.WindowPlatformService.UnregisterForegroundWindowChangedEvent(OnForegroundWindowChanged);
            }
            catch
            {
                // 忽略卸载阶段的平台服务异常。
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint hWnd, out NativeRect lpRect);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint hwnd, uint dwFlags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        nint hWnd,
        nint hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint uFlags);
}
