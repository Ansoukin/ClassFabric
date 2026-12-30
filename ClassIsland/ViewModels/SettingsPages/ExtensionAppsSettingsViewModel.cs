using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Platform;
using AvaloniaBitmap = Avalonia.Media.Imaging.Bitmap;
using AvaloniaWriteableBitmap = Avalonia.Media.Imaging.WriteableBitmap;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Icons;
using ClassIsland.Services;
using ClassIsland.Services.Suite;
using ClassIsland.Suite.Protocol;
using ClassIsland.Suite.Protocol.Models;
using ClassIsland.Suite.Protocol.Rpc;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace ClassIsland.ViewModels.SettingsPages;

public sealed record ExtensionAppQuickActionItem(
    string CapabilityId,
    string Label,
    string IconGlyph,
    string? ArgsJson);

public sealed record ExtensionAppEntryViewItem(
    string AppId,
    string DisplayName,
    string VersionText,
    bool IsOnline,
    bool IsInstalled,
    bool IsExecutableMissing,
    string StatusText,
    string InstallDir,
    string ExecutablePath,
    string DataDir,
    string? SettingsSchemaPath,
    AvaloniaBitmap? AppIcon,
    IReadOnlyList<string> Capabilities,
    IReadOnlyList<ExtensionAppQuickActionItem> QuickActions)
{
    public bool CanLaunch => IsInstalled && !IsExecutableMissing;
    public bool ShowLaunchButton => !IsOnline && CanLaunch;
    public bool HasQuickActions => QuickActions.Count > 0 && (IsOnline || CanLaunch);
    public bool HasAppIcon => AppIcon is not null;
    public string PathSummary => !string.IsNullOrWhiteSpace(DataDir) ? DataDir : InstallDir;
    public string PathToolTip => string.IsNullOrWhiteSpace(ExecutablePath)
        ? DataDir
        : $"程序路径：{ExecutablePath}\n数据目录：{DataDir}";
}

public partial class ExtensionAppsSettingsViewModel : ObservableObject
{
    private const string SettingsSchemaFileName = "suite-settings-schema.json";

    private static readonly ConcurrentDictionary<string, AvaloniaBitmap?> IconCache = new(StringComparer.OrdinalIgnoreCase);

    private static readonly JsonSerializerOptions SchemaJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public SettingsService SettingsService { get; }
    public ISuiteBusHostService SuiteBusHostService { get; }
    public IUriNavigationService UriNavigationService { get; }
    public ILogger<ExtensionAppsSettingsViewModel> Logger { get; }

    [ObservableProperty] private ObservableCollection<ExtensionAppEntryViewItem> _apps = [];
    [ObservableProperty] private ExtensionAppEntryViewItem? _selectedApp;
    [ObservableProperty] private bool _isRefreshing;
    [ObservableProperty] private bool _isLoadingConfig;
    [ObservableProperty] private bool _hasApps;
    [ObservableProperty] private bool _hasMultipleApps;

    [ObservableProperty] private SuiteSettingsSchema? _currentSchema;
    [ObservableProperty] private IReadOnlyDictionary<string, JsonElement>? _currentValues;
    [ObservableProperty] private IReadOnlyDictionary<string, string> _currentStorageTargets =
        new Dictionary<string, string>(StringComparer.Ordinal);
    [ObservableProperty] private long _currentRevision;
    [ObservableProperty] private bool _hasLoadedSchema;

    [ObservableProperty] private string _configSyncBannerText = string.Empty;
    [ObservableProperty] private bool _isConfigPermissionDenied;
    [ObservableProperty] private string _configWarningMessage = string.Empty;
    [ObservableProperty] private string _overlayPolicyDescription = string.Empty;

    public ExtensionAppsSettingsViewModel(
        SettingsService settingsService,
        ISuiteBusHostService suiteBusHostService,
        IUriNavigationService uriNavigationService,
        ILogger<ExtensionAppsSettingsViewModel> logger)
    {
        SettingsService = settingsService;
        SuiteBusHostService = suiteBusHostService;
        UriNavigationService = uriNavigationService;
        Logger = logger;
        UpdateOverlayPolicyDescription();
    }

    public void UpdateOverlayPolicyDescription()
    {
        OverlayPolicyDescription = SettingsService.Settings.SuiteIslandOverlayPolicy switch
        {
            1 => "桌面批注时课表岛条保持可见并自动避让顶栏；进入全屏白板或视频展台后自动退让，顶行区域完整可写。",
            2 => "书写画布、全屏白板与视频展台始终优先居顶，不遮挡板书视野。",
            _ => "无论桌面批注还是全屏白板，课表岛条均保持置顶可见，桌面批注自动避让顶栏区域。"
        };
    }

    public async Task RefreshAppsAsync(string? preferAppId = null, CancellationToken cancellationToken = default)
    {
        IsRefreshing = true;
        try
        {
            var registryEntries = await SuiteBusHostService
                .RefreshRegistryEntriesAsync(cancellationToken)
                .ConfigureAwait(false);
            var peersSnapshot = SuiteBusHostService.GetPeersSnapshot();
            var peersById = peersSnapshot.ToDictionary(p => p.AppId, StringComparer.OrdinalIgnoreCase);

            var built = new List<ExtensionAppEntryViewItem>();
            var visitedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var entry in registryEntries)
            {
                visitedIds.Add(entry.AppId);
                peersById.TryGetValue(entry.AppId, out var peer);
                var isOnline = peer?.IsOnline == true;
                var exeExists = !string.IsNullOrWhiteSpace(entry.ExecutablePath) && File.Exists(entry.ExecutablePath);
                var caps = peer is { IsOnline: true }
                    ? peer.ProvidedCapabilities
                    : entry.ProvidedCapabilities;
                var displayName = !string.IsNullOrWhiteSpace(peer?.DisplayName)
                    ? peer.DisplayName
                    : (string.IsNullOrWhiteSpace(entry.DisplayName) ? entry.AppId : entry.DisplayName);
                var version = !string.IsNullOrWhiteSpace(peer?.Version) ? peer.Version : entry.Version;
                var statusText = isOnline
                    ? "已联机运行"
                    : (exeExists ? "已安装 · 未运行" : "程序文件缺失");

                built.Add(new ExtensionAppEntryViewItem(
                    AppId: entry.AppId,
                    DisplayName: displayName,
                    VersionText: string.IsNullOrWhiteSpace(version) ? string.Empty : $"v{version}",
                    IsOnline: isOnline,
                    IsInstalled: exeExists || isOnline,
                    IsExecutableMissing: !isOnline && !exeExists,
                    StatusText: statusText,
                    InstallDir: entry.InstallDir ?? string.Empty,
                    ExecutablePath: entry.ExecutablePath ?? string.Empty,
                    DataDir: entry.DataDir ?? string.Empty,
                    SettingsSchemaPath: ResolveSchemaPath(entry),
                    AppIcon: TryLoadAppIcon(entry),
                    Capabilities: caps,
                    QuickActions: BuildQuickActions(caps)));
            }

            foreach (var peer in peersSnapshot)
            {
                if (visitedIds.Contains(peer.AppId))
                {
                    continue;
                }

                var statusText = peer.IsOnline ? "已联机运行" : "离线";
                built.Add(new ExtensionAppEntryViewItem(
                    AppId: peer.AppId,
                    DisplayName: string.IsNullOrWhiteSpace(peer.DisplayName) ? peer.AppId : peer.DisplayName,
                    VersionText: string.IsNullOrWhiteSpace(peer.Version) ? string.Empty : $"v{peer.Version}",
                    IsOnline: peer.IsOnline,
                    IsInstalled: peer.IsInstalled || peer.IsOnline,
                    IsExecutableMissing: !peer.IsInstalled && !peer.IsOnline,
                    StatusText: statusText,
                    InstallDir: string.Empty,
                    ExecutablePath: string.Empty,
                    DataDir: string.Empty,
                    SettingsSchemaPath: null,
                    AppIcon: null,
                    Capabilities: peer.ProvidedCapabilities,
                    QuickActions: BuildQuickActions(peer.ProvidedCapabilities)));
            }

            var targetId = preferAppId ?? SelectedApp?.AppId;
            var nextSelected = built.FirstOrDefault(a =>
                                   !string.IsNullOrWhiteSpace(targetId) &&
                                   string.Equals(a.AppId, targetId, StringComparison.OrdinalIgnoreCase))
                               ?? built.FirstOrDefault();

            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
            {
                Apps = new ObservableCollection<ExtensionAppEntryViewItem>(built);
                HasApps = Apps.Count > 0;
                HasMultipleApps = Apps.Count > 1;
                SelectedApp = nextSelected;
            });
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "刷新拓展应用列表失败。");
        }
        finally
        {
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => IsRefreshing = false);
        }
    }

    public async Task LoadSelectedAppConfigAsync(CancellationToken cancellationToken = default)
    {
        var app = SelectedApp;
        if (app is null)
        {
            CurrentSchema = null;
            CurrentValues = null;
            CurrentStorageTargets = new Dictionary<string, string>(StringComparer.Ordinal);
            HasLoadedSchema = false;
            IsConfigPermissionDenied = false;
            ConfigWarningMessage = string.Empty;
            ConfigSyncBannerText = string.Empty;
            return;
        }

        IsLoadingConfig = true;
        IsConfigPermissionDenied = false;
        ConfigWarningMessage = string.Empty;

        try
        {
            SuiteSettingsSchema? schema = null;
            if (!string.IsNullOrWhiteSpace(app.SettingsSchemaPath) && File.Exists(app.SettingsSchemaPath))
            {
                var json = await File.ReadAllTextAsync(app.SettingsSchemaPath, cancellationToken);
                schema = JsonSerializer.Deserialize<SuiteSettingsSchema>(json, SchemaJsonOptions);
            }

            if (schema is null)
            {
                CurrentSchema = null;
                CurrentValues = null;
                CurrentStorageTargets = new Dictionary<string, string>(StringComparer.Ordinal);
                HasLoadedSchema = false;
                ConfigWarningMessage = "当前拓展应用未提供集中设置清单，您可以点击上方“打开完整设置”进行配置。";
                ConfigSyncBannerText = string.Empty;
                return;
            }

            var storageTargets = CollectStorageTargets(schema);
            var snapshot = await SuiteBusHostService
                .GetPeerConfigSnapshotAsync(app.AppId, storageTargets, cancellationToken);

            CurrentSchema = schema;
            CurrentStorageTargets = storageTargets;
            CurrentRevision = snapshot?.Revision ?? 0;
            CurrentValues = snapshot?.Values ?? new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            HasLoadedSchema = true;
            ConfigSyncBannerText = app.IsOnline
                ? "已联机实时同步，修改后将立即生效。"
                : "应用当前未运行，修改会安全写入本地配置文件，下次启动自动生效。";
        }
        catch (SuiteRpcException ex) when (ex.Code == SuiteErrorCodes.UnauthorizedPeer)
        {
            IsConfigPermissionDenied = true;
            HasLoadedSchema = false;
            ConfigWarningMessage = "当前应用已关闭由 ClassFabric 集中调整设置。如需在此修改，请前往该应用的完整设置中开启集中控制权限。";
            ConfigSyncBannerText = string.Empty;
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "读取拓展应用 {AppId} 配置快照失败。", app.AppId);
            HasLoadedSchema = false;
            ConfigWarningMessage = "暂时无法读取该应用的设置内容，请稍后重试或直接打开其完整设置。";
            ConfigSyncBannerText = string.Empty;
        }
        finally
        {
            IsLoadingConfig = false;
        }
    }

    public async Task<(bool Succeeded, bool PermissionDenied, string? FeedbackMessage)> ApplySettingChangeAsync(
        string key,
        JsonElement value,
        CancellationToken cancellationToken = default)
    {
        var app = SelectedApp;
        if (app is null)
        {
            return (false, false, null);
        }

        try
        {
            var changes = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                [key] = value
            };

            SuiteConfigPatchResponse? response;
            try
            {
                response = await SuiteBusHostService
                    .PatchPeerConfigAsync(
                        app.AppId,
                        new SuiteConfigPatchRequest(CurrentRevision, changes),
                        CurrentStorageTargets,
                        cancellationToken);
            }
            catch (SuiteRpcException ex) when (ex.Code == SuiteErrorCodes.ConfigRevisionConflict)
            {
                // 修订号发生并发更新时自动刷新一次快照并重试写入，避免无谓报错。
                var latest = await SuiteBusHostService
                    .GetPeerConfigSnapshotAsync(app.AppId, CurrentStorageTargets, cancellationToken);
                if (latest is null)
                {
                    return (false, false, "配置已被其他位置更新，请刷新后再试。");
                }

                CurrentRevision = latest.Revision;
                response = await SuiteBusHostService
                    .PatchPeerConfigAsync(
                        app.AppId,
                        new SuiteConfigPatchRequest(CurrentRevision, changes),
                        CurrentStorageTargets,
                        cancellationToken);
            }

            if (response is null)
            {
                return (false, false, "未能定位该应用的数据目录，请先启动一次该应用后再试。");
            }

            CurrentRevision = response.NewRevision;
            IsConfigPermissionDenied = false;
            ConfigWarningMessage = string.Empty;

            var requiresRestart = CurrentSchema is not null && IsRestartRequiredKey(CurrentSchema, key);
            var feedback = requiresRestart
                ? "设置已保存，重启该应用后生效。"
                : (!app.IsOnline ? "设置已安全保存，下次启动该应用时生效。" : null);
            return (true, false, feedback);
        }
        catch (SuiteRpcException ex) when (ex.Code == SuiteErrorCodes.UnauthorizedPeer)
        {
            IsConfigPermissionDenied = true;
            ConfigWarningMessage = "当前应用已关闭由 ClassFabric 集中调整设置。如需在此修改，请前往该应用的完整设置中开启集中控制权限。";
            return (false, true, ConfigWarningMessage);
        }
        catch (SuiteRpcException ex) when (ex.Code == SuiteErrorCodes.ConfigValidationFailed)
        {
            return (false, false, string.IsNullOrWhiteSpace(ex.Message) ? "该设置值超出允许范围，请重新输入。" : ex.Message);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "保存拓展应用 {AppId} 设置项 {Key} 失败。", app.AppId, key);
            return (false, false, "保存设置时出现异常，请稍后重试。");
        }
    }

    private static string? ResolveSchemaPath(SuiteRegistryEntry entry)
    {
        if (!string.IsNullOrWhiteSpace(entry.SettingsSchemaPath) && File.Exists(entry.SettingsSchemaPath))
        {
            return entry.SettingsSchemaPath;
        }

        if (!string.IsNullOrWhiteSpace(entry.InstallDir))
        {
            var fallback = Path.Combine(entry.InstallDir, SettingsSchemaFileName);
            if (File.Exists(fallback))
            {
                return fallback;
            }
        }

        return null;
    }

    private AvaloniaBitmap? TryLoadAppIcon(SuiteRegistryEntry entry)
    {
        var candidatePaths = new List<string>();
        if (!string.IsNullOrWhiteSpace(entry.IconPath))
        {
            var resolved = Path.IsPathRooted(entry.IconPath)
                ? entry.IconPath
                : (!string.IsNullOrWhiteSpace(entry.InstallDir)
                    ? Path.Combine(entry.InstallDir, entry.IconPath)
                    : entry.IconPath);

            // 若旧注册项仍指向无底色的同名 PNG，且同目录存在白底应用图标 .ico，优先使用 .ico 避免深色主题发黑。
            if (resolved.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                var siblingIco = Path.ChangeExtension(resolved, ".ico");
                if (File.Exists(siblingIco))
                {
                    candidatePaths.Add(siblingIco);
                }
            }

            candidatePaths.Add(resolved);
        }

        if (!string.IsNullOrWhiteSpace(entry.InstallDir))
        {
            candidatePaths.Add(Path.Combine(entry.InstallDir, "Assets", "AppLogo.ico"));
            candidatePaths.Add(Path.Combine(entry.InstallDir, "AppLogo.ico"));
            candidatePaths.Add(Path.Combine(entry.InstallDir, "Assets", "AppLogo.png"));
            candidatePaths.Add(Path.Combine(entry.InstallDir, "AppLogo.png"));
            candidatePaths.Add(Path.Combine(entry.InstallDir, "icon.png"));
        }

        foreach (var path in candidatePaths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!File.Exists(path))
            {
                continue;
            }

            var bitmap = LoadCachedBitmapFromFile(path);
            if (bitmap is not null)
            {
                return bitmap;
            }
        }

        if (OperatingSystem.IsWindows() &&
            !string.IsNullOrWhiteSpace(entry.ExecutablePath) &&
            File.Exists(entry.ExecutablePath))
        {
            return LoadCachedExecutableIconWindows(entry.ExecutablePath);
        }

        return null;
    }

    private AvaloniaBitmap? LoadCachedBitmapFromFile(string path)
    {
        try
        {
            var stamp = File.GetLastWriteTimeUtc(path).Ticks;
            var cacheKey = $"file|{path}|{stamp}";
            return IconCache.GetOrAdd(cacheKey, _ =>
            {
                if (path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) && OperatingSystem.IsWindows())
                {
                    return ExtractWindowsIconAsBitmap(path, 128);
                }

                // 读入内存后再解码，避免锁定拓展应用图标文件而阻塞对端热更新。
                var bytes = File.ReadAllBytes(path);
                using var ms = new MemoryStream(bytes, writable: false);
                return new AvaloniaBitmap(ms);
            });
        }
        catch (Exception ex)
        {
            Logger.LogDebug(ex, "读取拓展应用图标文件失败：{Path}", path);
            return null;
        }
    }

    [SupportedOSPlatform("windows")]
    private AvaloniaBitmap? LoadCachedExecutableIconWindows(string executablePath)
    {
        try
        {
            var stamp = File.GetLastWriteTimeUtc(executablePath).Ticks;
            var cacheKey = $"exe|{executablePath}|{stamp}";
            return IconCache.GetOrAdd(cacheKey, _ => ExtractWindowsIconAsBitmap(executablePath, 128));
        }
        catch (Exception ex)
        {
            Logger.LogDebug(ex, "从拓展应用可执行文件提取图标失败：{Path}", executablePath);
            return null;
        }
    }

    [SupportedOSPlatform("windows")]
    private static AvaloniaBitmap? ExtractWindowsIconAsBitmap(string filePath, int targetSize)
    {
        var icons = new nint[1];
        var ids = new uint[1];
        var extracted = PrivateExtractIconsW(filePath, 0, targetSize, targetSize, icons, ids, 1, 0);
        var hIcon = extracted > 0 ? icons[0] : nint.Zero;
        if (hIcon == nint.Zero)
        {
            return null;
        }

        try
        {
            if (!GetIconInfo(hIcon, out var iconInfo))
            {
                return null;
            }

            try
            {
                var hBitmap = iconInfo.ColorBitmap != nint.Zero ? iconInfo.ColorBitmap : iconInfo.MaskBitmap;
                if (hBitmap == nint.Zero)
                {
                    return null;
                }

                if (GetObjectW(hBitmap, Marshal.SizeOf<Win32Bitmap>(), out var bmpInfo) == 0 ||
                    bmpInfo.Width <= 0 || bmpInfo.Height <= 0)
                {
                    return null;
                }

                var width = bmpInfo.Width;
                var height = bmpInfo.Height;
                var pixels = new byte[width * height * 4];
                var header = new BitmapInfoHeader
                {
                    Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
                    Width = width,
                    Height = -height,
                    Planes = 1,
                    BitCount = 32,
                    Compression = 0
                };

                var screenDc = GetDC(nint.Zero);
                if (screenDc == nint.Zero)
                {
                    return null;
                }

                try
                {
                    var lines = GetDIBits(screenDc, hBitmap, 0, (uint)height, pixels, ref header, 0);
                    if (lines == 0)
                    {
                        return null;
                    }
                }
                finally
                {
                    ReleaseDC(nint.Zero, screenDc);
                }

                var hasAlpha = false;
                for (var i = 3; i < pixels.Length; i += 4)
                {
                    if (pixels[i] != 0)
                    {
                        hasAlpha = true;
                        break;
                    }
                }

                if (!hasAlpha)
                {
                    for (var i = 3; i < pixels.Length; i += 4)
                    {
                        pixels[i] = 255;
                    }
                }

                var wb = new AvaloniaWriteableBitmap(
                    new PixelSize(width, height),
                    new Vector(96, 96),
                    PixelFormat.Bgra8888,
                    AlphaFormat.Unpremul);
                using (var fb = wb.Lock())
                {
                    var rowBytes = width * 4;
                    for (var y = 0; y < height; y++)
                    {
                        Marshal.Copy(pixels, y * rowBytes, fb.Address + y * fb.RowBytes, rowBytes);
                    }
                }

                return wb;
            }
            finally
            {
                if (iconInfo.ColorBitmap != nint.Zero) DeleteObject(iconInfo.ColorBitmap);
                if (iconInfo.MaskBitmap != nint.Zero) DeleteObject(iconInfo.MaskBitmap);
            }
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Win32IconInfo
    {
        public int IsIcon;
        public int XHotspot;
        public int YHotspot;
        public nint MaskBitmap;
        public nint ColorBitmap;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Win32Bitmap
    {
        public int Type;
        public int Width;
        public int Height;
        public int WidthBytes;
        public ushort Planes;
        public ushort BitsPixel;
        public nint Bits;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ClrUsed;
        public uint ClrImportant;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint PrivateExtractIconsW(
        string szFileName,
        int nIconIndex,
        int cxIcon,
        int cyIcon,
        [Out] nint[] phicon,
        [Out] uint[] piconid,
        uint nIcons,
        uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetIconInfo(nint hIcon, out Win32IconInfo piconinfo);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint hIcon);

    [DllImport("user32.dll")]
    private static extern nint GetDC(nint hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(nint hWnd, nint hDC);

    [DllImport("gdi32.dll")]
    private static extern int GetObjectW(nint hObject, int nCount, out Win32Bitmap lpObject);

    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(
        nint hdc,
        nint hbm,
        uint start,
        uint cLines,
        [Out] byte[] lpvBits,
        ref BitmapInfoHeader lpbmi,
        uint usage);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint hObject);

    private static bool IsRestartRequiredKey(SuiteSettingsSchema schema, string key)
    {
        foreach (var section in schema.Sections)
        {
            if (CheckItems(section.Items, key))
            {
                return true;
            }
        }

        return false;

        static bool CheckItems(IReadOnlyList<SuiteSettingsItem> items, string targetKey)
        {
            foreach (var item in items)
            {
                if (string.Equals(item.Key, targetKey, StringComparison.Ordinal))
                {
                    return !item.HotApply;
                }

                if (item.Children is { Count: > 0 } && CheckItems(item.Children, targetKey))
                {
                    return true;
                }
            }

            return false;
        }
    }

    private static Dictionary<string, string> CollectStorageTargets(SuiteSettingsSchema schema)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var section in schema.Sections)
        {
            CollectItems(section.Items, map);
        }

        return map;

        static void CollectItems(IReadOnlyList<SuiteSettingsItem> items, Dictionary<string, string> target)
        {
            foreach (var item in items)
            {
                if (!string.IsNullOrWhiteSpace(item.StorageTarget))
                {
                    target[item.Key] = item.StorageTarget;
                }

                if (item.Children is { Count: > 0 })
                {
                    CollectItems(item.Children, target);
                }
            }
        }
    }

    private static IReadOnlyList<ExtensionAppQuickActionItem> BuildQuickActions(IReadOnlyList<string> capabilities)
    {
        var result = new List<ExtensionAppQuickActionItem>();
        var capSet = new HashSet<string>(capabilities, StringComparer.OrdinalIgnoreCase);

        if (capSet.Contains("inkglide.toolbar.setMode"))
        {
            result.Add(new ExtensionAppQuickActionItem(
                "inkglide.toolbar.setMode",
                "打开白板",
                FluentIcons.WhiteboardRegular,
                """{"mode":"Whiteboard"}"""));
        }

        if (capSet.Contains("inkglide.booth.toggle"))
        {
            result.Add(new ExtensionAppQuickActionItem(
                "inkglide.booth.toggle",
                "视频展台",
                FluentIcons.CameraRegular,
                null));
        }

        if (capSet.Contains("inkglide.frandom.pick"))
        {
            result.Add(new ExtensionAppQuickActionItem(
                "inkglide.frandom.pick",
                "课堂点名",
                FluentIcons.PeopleRegular,
                """{"count":1}"""));
        }

        if (capSet.Contains("inkglide.timer.start"))
        {
            result.Add(new ExtensionAppQuickActionItem(
                "inkglide.timer.start",
                "课堂计时",
                FluentIcons.ClockRegular,
                null));
        }

        return result;
    }
}
