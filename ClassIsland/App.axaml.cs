
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Abstractions.Services.Management;
using ClassIsland.Core.Controls;
using ClassIsland.Shared;
using ClassIsland.Models;
using ClassIsland.Models.Profile;
using ClassIsland.ViewModels;
using ClassIsland.Services;
using ClassIsland.Services.AppUpdating;
using ClassIsland.Services.Management;
using ClassIsland.Services.WebDav;
using ClassIsland.Services.SpeechService;
using ClassIsland.Views;
// using ClassIsland.Views.SettingPages;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using UpdateStatus = ClassIsland.Shared.Enums.UpdateStatus;
#if DEBUG
using JetBrains.Profiler.Api;
#endif
using ClassIsland.Core;
using ClassIsland.Core.Icons;
using Sentry;
using ClassIsland.Shared.IPC.Abstractions.Services;
using dotnetCampus.Ipc.CompilerServices.GeneratedProxies;
using ClassIsland.Services.Automation.Triggers;
using ClassIsland.Shared.Helpers;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Core.Plugins;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Abstractions.Services.SpeechService;
using ClassIsland.Core.Abstractions.Services.UI;
using ClassIsland.Core.Assists;
using ClassIsland.Core.Controls.IconSources;
using ClassIsland.Core.Enums;
using ClassIsland.Core.Helpers;
using ClassIsland.Core.Helpers.UI;
using ClassIsland.Core.Services;
using ClassIsland.Core.Services.UI;
using ClassIsland.Enums;
using ClassIsland.Platforms.Abstraction;
using ClassIsland.Platforms.Abstraction.Enums;
using ClassIsland.Platforms.Abstraction.Models;
using ClassIsland.Services.UI;
using ClassIsland.Shared.Protobuf.AuditEvent;
using ClassIsland.Shared.Protobuf.Enum;
using FluentAvalonia.UI.Controls;
using FluentAvalonia.UI.Controls.Primitives;
using FluentAvalonia.UI.Windowing;
using HotAvalonia;
using Empty = Google.Protobuf.WellKnownTypes.Empty;

namespace ClassIsland;
/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : AppBase, IAppHost
{

    private const string BuildTypeInternal =
#if SelfContained
        "selfContained";
#elif AoT
        "aot";
#elif MonoAoT
        "monoaot";
#else
        "full";
#endif

    private CrashWindow? CrashWindow;
    public Mutex? Mutex { get; set; }
    public bool IsMutexCreateNew { get; set; } = false;
    private ILogger<App>? Logger { get; set; }
    //public static IHost? Host;


    public static T GetService<T>() => IAppHost.GetService<T>();

    public bool IsSentryEnabled { get; set; } = false;

    private bool _isStartedCompleted = false;
    private bool _isProfileLoadFailed;

    internal static bool IsCrashed { get; set; } = false;

    internal static bool _isCriticalSafeModeEnabled = false;

    internal static bool AutoDisableCorruptPlugins
    {
        get
        {
            try
            {
                return ((App)Current).Settings.AutoDisableCorruptPlugins;
            }
            catch
            {
                return true;
            }
        }
    }

    public override bool IsDevelopmentBuild =>
#if DevelopmentBuild
        true
#else
        false
#endif
    ;

    public override bool IsMsix => _isMsix;

    public static readonly bool _isMsix =
#if IsMsix
        true
#else
        false
#endif
    ;

    public override string OperatingSystem { get; internal set; } = "unknown";
    
    public override string BuildType { get; } = BuildTypeInternal;

    public override string PackagingType { get; internal set; } = "folderClassic";

    public override string Platform =>
#if PLATFORM_x64
    "x64"
#elif PLATFORM_x86
    "x86"
#elif PLATFORM_ARM64
    "arm64"
#elif PLATFORM_ARM
    "arm"
#elif PLATFORM_Any
    "any"
#else
    #if PublishBuilding
    #error "在发布构建中不应出现未知架构"
    #endif
    "unknown"
#endif
        ;

    public EventHandler? Initialized;

    public App()
    {
        //AppContext.SetSwitch("Switch.System.Windows.Input.Stylus.EnablePointerSupport", true);
        //TaskScheduler.UnobservedTaskException += TaskSchedulerOnUnobservedTaskException;
    }

    private void ActivatePackageType()
    {
        if (IsMsix)
        {
            PackagingType = "msix";
            return;
        }

        if (System.OperatingSystem.IsAndroid())
        {
            PackagingType = "apk";
            return;
        }

        var exeDir = Path.GetDirectoryName(Environment.ProcessPath) ?? "./";
        var packageTypeDir = Path.Combine(Environment.GetEnvironmentVariable("ClassIsland_PackageRoot") ?? exeDir,
            "PackageType");
        var fallbackPackageTypeDir = Path.Combine(exeDir, "../", "PackageType");
        var packagingRoot = Path.GetFullPath(Environment.GetEnvironmentVariable("ClassIsland_PackageRoot") ??
                                             Path.Combine(exeDir, "../"));
        if (File.Exists(packageTypeDir))
        {
            try
            {
                PackagingType = File.ReadAllText(packageTypeDir);
                CommonDirectories.AppPackageRoot = packagingRoot;
                return;
            }
            catch (Exception e)
            {
                // ignored
            }
        }

        if (File.Exists(fallbackPackageTypeDir))
        {
            try
            {
                PackagingType = File.ReadAllText(fallbackPackageTypeDir);
                CommonDirectories.AppPackageRoot = packagingRoot;
                return;
            }
            catch (Exception e)
            {
                // ignored
            }
        }
    }

    private void ActivateAppDirectories()
    {
        PackagingType = PackagingType.Replace(Environment.NewLine, "").Trim();

        ExecutingEntrance = Environment.ProcessPath?.Replace(".dll", PlatformExecutableExtension) ?? "";
        CommonDirectories.AppRootFolderPath = PackagingType switch
        {
            "folder" => Path.Combine(CommonDirectories.AppPackageRoot, "data"),
            "installer" or "deb" or "appImage" or "pkg" or "msix" or "apk" => Path.GetFullPath(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClassIsland", "Data")),
            _ => System.OperatingSystem.IsMacOS() ? Path.GetFullPath(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClassIsland", "Data")) :
                CommonDirectories.AppRootFolderPath
        };

        if (!Directory.Exists(CommonDirectories.AppRootFolderPath))
        {
            Directory.CreateDirectory(CommonDirectories.AppRootFolderPath);
        }

        PlatformServices.BlobRootFolderPath = CommonDirectories.AppBlobFolderPath;

        if (File.Exists(Path.Combine(CommonDirectories.AppPackageRoot, "ClassFabric" + PlatformExecutableExtension)))
        {
            ExecutingEntrance =
                Path.Combine(CommonDirectories.AppPackageRoot, "ClassFabric" + PlatformExecutableExtension);
        }
        else
        {
            ExecutingEntrance = Environment.ProcessPath?.Replace(".dll", PlatformExecutableExtension) ?? "";
        }
    }

    public override void Initialize()
    {
        // 必须先于任何目录创建执行，否则新目录被部分占用会阻断整体迁移；2.1.1.7 起连同调用点一并删除。
        LegacyBrandDataMigrator.Run();
        PopupTransparencyCorrector.Start();
        Environment.CurrentDirectory = Path.GetDirectoryName(Environment.ProcessPath) ?? "./";
        ActivatePackageType();
        ActivateAppDirectories();
        if (!Design.IsDesignMode && !System.OperatingSystem.IsAndroid())
        {
            PendingBackupRestoreHelper.ApplyIfPending();
        }
        if (!Design.IsDesignMode && !System.OperatingSystem.IsMacOS() && !System.OperatingSystem.IsAndroid())
        {
            this.EnableHotReload();
        }
        AvaloniaXamlLoader.Load(this);
        if (DesktopLifetime != null)
        {
            DesktopLifetime.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        }
        IconExpressionHelper.RegisterHandler("fluent", args => new FluentIconSource(args[0]));
        IconExpressionHelper.RegisterHandler("lucide", args => new LucideIconSource(args[0]));
        IconExpressionHelper.RegisterHandler("sfsymbols", args => new SFSymbolsIconSource(args[0]));
        IconExpressionHelper.RegisterHandler("bitmap", args => new FABitmapIconSource
        {
            UriSource = new Uri(args[0]),
            ShowAsMonochrome = args.Length >= 2  && bool.TryParse(args[2], out var r1) && r1
        });
        IconExpressionHelper.RegisterHandler("sticker", args =>
            IAppHost.TryGetService<IManagementService>()?.Policy.DisableEasterEggs == true
            ? args.Length >= 2 ? IconExpressionHelper.TryParseOrNull(args[1]) : new FAFontIconSource()
            : Uri.TryCreate(args[0], UriKind.Absolute, out var uri)
                ? new AdvancedImageIconSource { Uri = uri.ToString() }
                : new FluentIconSource(FluentIcons.ImageRegular));
        IconExpressionHelper.RegisterHandler("img", args => new AdvancedImageIconSource()
        {
            Uri = args[0]
        });
        SentrySdk.ConfigureScope(s =>
        {
            s.SetTag("subChannel", AppSubChannel);
            s.SetTag("subChannel.os", OperatingSystem);
            s.SetTag("subChannel.platform", Platform);
            s.SetTag("subChannel.buildType", BuildType);
            s.SetTag("subChannel.packagingType", PackagingType);
        });
        Popup.IsOpenProperty.Changed.AddClassHandler<Popup>(PopupIsOpenChanged);
        base.Initialize();
    }

    private static void PopupIsOpenChanged(Popup popup, AvaloniaPropertyChangedEventArgs args)
    {
        // HACK: 由于未知原因，在 Linux 等平台上空的 Popup 会变成一个 300x200 的空白窗口。（#1676 In ClassFabric/ClassFabric）
        // 这导致教学浮窗出现时，屏幕左上角也会出现一个空白浮窗。此处通过将这个窗口移走，缓解了这个问题
        if (popup.IsOpen)
        {
            InitPopup(popup);
        }
    }

    private static void InitPopup(Popup popup)
    {
        if (popup.Child is not { Width: 0, Height: 0 } child ||
            TopLevel.GetTopLevel(child) is not WindowBase topLevel)
        {
            return;
        }

        PlatformServices.WindowPlatformService.SetWindowFeature(topLevel, WindowFeatures.Transparent, true);
        topLevel.TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        topLevel.Background = Brushes.Transparent;
    }

    private static void CurrentDomainOnProcessExit(object? sender, EventArgs e)
    {
        if (IsCrashed)
        {
            return;
        }

        try
        {
            var startupCountFilePath = Path.Combine(CommonDirectories.AppRootFolderPath, ".startup-count");
            if (File.Exists(startupCountFilePath))
            {
                File.Delete(startupCountFilePath);
            }
        }
        catch (Exception exception)
        {
            // ignored
        }
    }

    private void TaskSchedulerOnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();
        Dispatcher.UIThread.Invoke(() =>
        {
            ProcessUnhandledException(e.Exception);
        });
    }

    public static ApplicationCommand ApplicationCommand
    {
        get;
        set;
    } = new();

    public Settings Settings { get; set; } = new();

    private void App_OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // COMException: UCEERR_RENDERTHREADFAILURE (0x88980406)
        if (e.Exception is COMException comException && (uint)comException.HResult == 0x88980406)
        {
            ProcessWpfCriticalException(e.Exception);
            return;
        }
        try
        {
            ProcessUnhandledException(e.Exception);
        }
        catch
        {
            ProcessWpfCriticalException(e.Exception);
        }
        e.Handled = true;
    }

    private void ProcessWpfCriticalException(Exception ex)
    {
        Avalonia.Threading.Dispatcher.UIThread.ShutdownFinished += (_, _) =>
        {
            DiagnosticService.ProcessCriticalException(ex);
        };
        Stop();
    }

    internal async void ProcessUnhandledException(Exception e, bool critical=false)
    {
#if DEBUG
        // if (e.GetType() == typeof(ResourceReferenceKeyNotFoundException))
        // {
        //     return;
        // }
#endif
        Logger?.LogCritical(e, "发生严重错误");
        IsCrashed = true;
        var safe = _isCriticalSafeModeEnabled && (!(IAppHost.TryGetService<IWindowRuleService>()?.IsForegroundWindowClassIsland() ?? false));

        //Settings.DiagnosticCrashCount++;
        //Settings.DiagnosticLastCrashTime = DateTime.Now;

        if (!critical)  // 全局未捕获的异常应该由 SentrySdk 自行捕获。
        {
            SentrySdk.CaptureException(e, scope =>
            {
                scope.Level = SentryLevel.Fatal;
            });
        }

        var plugins = DiagnosticService.GetPluginsByStacktrace(e);
        var disabled = DiagnosticService.DisableCorruptPlugins(plugins);
        var managementService = IAppHost.TryGetService<IManagementService>();
        if (managementService is IManagementService { IsManagementEnabled: true, Connection: ManagementServerConnection connection })
        {
            connection.LogAuditEvent(AuditEvents.AppCrashed, new AppCrashed()
            {
                Stacktrace = e.ToString()
            });
        }
        if (!safe)
        {
            var traceId = SentrySdk.GetTraceHeader()?.TraceId;
            var crashInfo = e.ToString();
            if (plugins.Count > 0)
            {
                var pluginsWarning = ClassIsland.Assets.Localization.Main.Localization.CrashPluginsWarning+Environment.NewLine
                                     + string.Join(Environment.NewLine, plugins.Select(x => $"- {x.Manifest.Name} [{x.Manifest.Id},{x.Manifest.Version}]"))
                                     + (disabled
                                         ? Environment.NewLine+ClassIsland.Assets.Localization.Main.Localization.CrashPluginsDisabled
                                         : "")
                    +Environment.NewLine+ "================================"+Environment.NewLine;
                crashInfo = pluginsWarning + crashInfo;
            }
            if (traceId != null)
            {
                var traceInfo = $"""
                                 {ClassIsland.Assets.Localization.Main.Localization.CrashTraceInfoHeader}
                                 TraceID: {traceId}
                                 ================================

                                 """;
                crashInfo = traceInfo + crashInfo;
            }
            CrashWindow = new CrashWindow()
            {
                CrashInfo = crashInfo,
                AllowIgnore = _isStartedCompleted && !critical,
                IsCritical = critical
            };
            await CrashWindow.ShowModal();
            return;
        }

        switch (Settings.CriticalSafeModeMethod)
        {
            case 2 when critical:
            case 3 when critical:
            case 0:
                Logger?.LogInformation("因教学安全模式设定，应用将自动退出");
                Stop();
                break;
            case 1:
                Logger?.LogInformation("因教学安全模式设定，应用将自动静默重启");
                Restart(["-q", "-m"]);
                break;
            case 2:
                Logger?.LogInformation("因教学安全模式设定，应用将忽略异常并显示一条通知");
                try
                {
                    await PlatformServices.DesktopToastService.ShowToastAsync(ClassIsland.Assets.Localization.Main.Localization.CrashReportToastTitle, string.Format(ClassIsland.Assets.Localization.Main.Localization.CrashReportToastBody, e.Message));
                }
                catch (Exception exception)
                {
                    Logger?.LogError(exception, "显示通知失败");
                }
                break;
            case 3:
                Logger?.LogInformation("因教学安全模式设定，应用将直接忽略异常");
                break;
            default:
                Logger?.LogWarning("无效的教学安全模式设置：{}", Settings.CriticalSafeModeMethod);
                break;
        }
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IControlledApplicationLifetime lifetime)
        {
            lifetime.Startup += DesktopLifetimeOnStartup;
        }

        if (Design.IsDesignMode)
        {
            return;
        }
        if (bool.TryParse(GlobalStorageService.GetValue("UseNativeTitlebar"), out var b))
        {
            IThemeService.UseNativeTitlebar = b;
        }
        else
        {
            IThemeService.UseNativeTitlebar = !System.OperatingSystem.IsWindows() 
                                              || AvaloniaUnsafeAccessorHelpers.GetActiveWin32CompositionMode() 
                                                    != Win32CompositionMode.WinUIComposition;
        }

        if (IThemeService.UseNativeTitlebar)
        {
            var property = Window.ExtendClientAreaToDecorationsHintProperty;
            var propertyType = typeof(AvaloniaProperty);
            var metadataField = propertyType
                .GetFields(BindingFlags.NonPublic | BindingFlags.Instance)
                .First(x => x.Name == "_metadata");
            var metadata = metadataField.GetValue(property) as Dictionary<Type, AvaloniaPropertyMetadata>;
            var appWindowType = typeof(FAAppWindow);
            if (metadata?.ContainsKey(appWindowType) ?? false)
            {
                metadata[appWindowType] = new StyledPropertyMetadata<bool>(false);
            }
        }
    }

    private async void DesktopLifetimeOnStartup(object? sender, ControlledApplicationLifetimeStartupEventArgs e)
    {
        Init();
    }

    internal async void Init()
    {
        AppBase.CurrentLifetime = ClassIsland.Core.Enums.ApplicationLifetime.Initializing;
        var isDesktop = SetupPlatformEnvironment();
        Initialized?.Invoke(this, EventArgs.Empty);
        var transaction = SentrySdk.StartTransaction(
            "startup",
            "startup"
        );
        SentrySdk.ConfigureScope(s => s.Transaction = transaction);
        var spanPreInit = transaction.StartChild("startup-init");
        Dispatcher.UIThread.UnhandledException += App_OnDispatcherUnhandledException;
        ApplyStartupLocalizationAndDiagnostics();

        bool isSystemSpeechSystemExist = false;
        // 启动前置闸门：单实例、临时目录、桌面运行、目录可写、崩溃计数与恢复模式。
        // 返回 true 表示启动已被拦截（进程自行退出或转入恢复窗口），主流程直接返回。
        var startupCountFilePath = Path.Combine(CommonDirectories.AppRootFolderPath, ".startup-count");
        if (await RunStartupGateChecksAsync(transaction, spanPreInit, startupCountFilePath))
            return;

        RunPreHostPreparations(spanPreInit);
        await BuildHostAsync(spanPreInit);
        if (await TryRunLegacyImportAsync())
            return;
        var (shouldReturn, spanLaunching) = await LaunchCoreServicesAsync(transaction, isSystemSpeechSystemExist);
        if (shouldReturn)
            return;
        await InitializeMainWindowAndServicesAsync(transaction, spanLaunching, startupCountFilePath, isDesktop);
    }

    // 桌面平台的视图宿主与占位根窗口要在任何业务窗口创建前就位
    private bool SetupPlatformEnvironment()
    {
        if (System.OperatingSystem.IsAndroid() || System.OperatingSystem.IsIOS() || ApplicationCommand.Mobile)
        {
            Styles.Add(new Style(x => x.OfType<ComboBox>())
            {
                Setters = { new Setter(ComboBoxAssist.UseDrawerProperty, true) }
            });
        }
        var isDesktop = System.OperatingSystem.IsWindows() || System.OperatingSystem.IsMacOS() || System.OperatingSystem.IsLinux();
        if (isDesktop)
        {
            IViewHostProvider.Instance = new WindowViewHostProvider(ApplicationCommand.Mobile);
        }
        
        if (isDesktop)
        {
            CreatePhonyRootWindow();
            PlatformServices.WindowPlatformService.SetWindowFeature(PhonyRootWindow, WindowFeatures.ToolWindow | WindowFeatures.SkipManagement | WindowFeatures.Transparent, true);
        }
        return isDesktop;
    }

    // 启动期诊断与界面语言：语言文化必须在任何用户可见 UI 读取前定死
    private void ApplyStartupLocalizationAndDiagnostics()
    {
        MyWindow.ShowOssWatermark = ApplicationCommand.ShowOssWatermark;
        DiagnosticService.BeginStartup();
        ConsoleService.InitializeConsole();
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var uiCulture = LanguageService.ResolveCulture(LanguageService.ReadLanguageCodeFromSettingsFile());
        Thread.CurrentThread.CurrentUICulture = uiCulture;
        // CurrentUICulture 底层是 AsyncLocal，仅随 Init 的 ExecutionContext 流转；Dispatcher/输入
        // 事件回调使用独立的 ExecutionContext，会回退系统语言。必须同时设置进程级默认，
        // 用户交互路径（打开设置窗口、托盘菜单等）才能使用所选语言。
        CultureInfo.DefaultThreadCurrentUICulture = uiCulture;
        Thread.CurrentThread.CurrentCulture = uiCulture;
        CultureInfo.DefaultThreadCurrentCulture = uiCulture;
        // ToggleSwitch 的全局开/关文案在 Core 样式中通过 DynamicResource 引用，此处按当前界面语言写入。
        Resources["ToggleSwitchOnContent"] = Assets.Localization.Main.Localization.ToggleSwitchOn;
        Resources["ToggleSwitchOffContent"] = Assets.Localization.Main.Localization.ToggleSwitchOff;
    }

    private async Task<bool> RunStartupGateChecksAsync(ITransactionTracer transaction, ISpan spanPreInit, string startupCountFilePath)
    {
        // 检测 Mutex
        if (!IsMutexCreateNew && !Design.IsDesignMode)
        {
            if (!ApplicationCommand.WaitMutex)
            {
                spanPreInit.Finish();
                transaction.Finish();
                
                if (ApplicationCommand.Autostartup)
                {
                    // 自启动模式，直接退出
                    Environment.Exit(0);
                    return true;
                }
                
                await ProcessInstanceExisted();
                Environment.Exit(0);
                return true;
            }
        }
        
#if RELEASE
        // 开发者预览提示已移到设置装载之后（下方 spanLoadingSettings 之后）：
        // 这里（Mutex 检查后）DI 还没装配、Settings 还是空实例，旧位置一构造窗口就抛
        // "Service is null"，且那时读抑制开关永远 false，永久关闭形同虚设。
#endif

        // 检测临时目录
        if (await TryWarnRunningInTempDirectoryAsync())
            return true;
        // 检测桌面文件夹
        if (await TryWarnRunningOnDesktopAsync())
            return true;
        // 检测目录是否可以访问
        if (!await TryEnsureAppRootWritableAsync())
            return true;
        if (await HandleStartupCountAndRecoveryAsync(startupCountFilePath, transaction))
            return true;
        return false;
    }

    // 应用目录在临时文件夹时提醒（常见于解压后直接双击运行）；用户坚持才放行
    private async Task<bool> TryWarnRunningInTempDirectoryAsync()
    {
        if (!Environment.CurrentDirectory.Contains(Path.GetTempPath()))
            return false;
        var forceRunButton = new FATaskDialogButton(ClassIsland.Assets.Localization.Main.Localization.ForceRunButton, false);
        var tempDirDialog = new FATaskDialog()
        {
            Title = "ClassFabric",
            Header = ClassIsland.Assets.Localization.Main.Localization.TempDirHeader,
            Content = ClassIsland.Assets.Localization.Main.Localization.TempDirContent,
            XamlRoot = GetRootWindow(),
            Buttons =
            [
                new FATaskDialogButton(ClassIsland.Assets.Localization.Main.Localization.OkButton, true)
                {
                    IsDefault = true
                },
                forceRunButton
            ]
        };
        ApplyDangerButtonStyle(tempDirDialog, forceRunButton);
        if (!Equals(await tempDirDialog.ShowAsync(), false))
        {
            Environment.Exit(0);
            return true;
        }

        Logger?.LogWarning("检测到应用正在临时目录 {CurrentDirectory} 下运行，用户选择继续启动。", Environment.CurrentDirectory);
        return false;
    }

    // 桌面目录直接运行会让数据目录散落在桌面，首次运行时提醒并退出
    private async Task<bool> TryWarnRunningOnDesktopAsync()
    {
        if (Environment.CurrentDirectory != Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) || Settings.IsWelcomeWindowShowed)
            return false;
        var r = await CommonTaskDialogs.ShowDialog(ClassIsland.Assets.Localization.Main.Localization.DesktopRunHeader, ClassIsland.Assets.Localization.Main.Localization.DesktopRunContent);
        if (r == (object)true)
        {
            Environment.Exit(0);
            return true;
        }
        return false;
    }

    // 应用根目录必须可写，用探针文件验证；失败时说明原因并退出
    private async Task<bool> TryEnsureAppRootWritableAsync()
    {
        try
        {
            var testWritePath = Path.Combine(CommonDirectories.AppRootFolderPath, "./.test-write");
            await File.WriteAllTextAsync(testWritePath, "");
            File.Delete(testWritePath);
        }
        catch (Exception ex)
        {
            await CommonTaskDialogs.ShowDialog(ClassIsland.Assets.Localization.Main.Localization.DirectoryPermissionErrorHeader, string.Format(ClassIsland.Assets.Localization.Main.Localization.DirectoryPermissionErrorBody, ex.Message)+Environment.NewLine+Environment.NewLine+ClassIsland.Assets.Localization.Main.Localization.DirectoryPermissionErrorFooter);
            Environment.Exit(0);
            return false;
        }
        return true;
    }

    // 连续崩溃计数达到 5 次时询问是否进入恢复模式；恢复模式弹出恢复窗口后终止本次启动
    private async Task<bool> HandleStartupCountAndRecoveryAsync(string startupCountFilePath, ITransactionTracer transaction)
    {
        var startupCount = File.Exists(startupCountFilePath)
            ? (int.TryParse(await File.ReadAllTextAsync(startupCountFilePath), out var count) ? count + 1 : 1)
            : 1;
        if (startupCount >= 5 && ApplicationCommand is { Recovery: false, Quiet: false })
        {
            Logger?.LogDebug("应用多次启动失败。startupCount={startupCount}",startupCount);
            var dialog = new FATaskDialog()
            {
                Title = ClassIsland.Assets.Localization.Main.Localization.RecoveryModeTitle,
                Content = ClassIsland.Assets.Localization.Main.Localization.RecoveryModeContent,
                XamlRoot = GetRootWindow(),
                Buttons =
                [
                    new FATaskDialogButton(ClassIsland.Assets.Localization.Main.Localization.CancelButton, false),
                    new FATaskDialogButton(ClassIsland.Assets.Localization.Main.Localization.EnterRecoveryModeButton, true)
                    {
                        IsDefault = true
                    }
                ],
            };
            var r = await dialog.ShowAsync();
            if (Equals(r, true))
            {
                ApplicationCommand.Recovery = true;
            }
        }
        // 恢复模式
        if (ApplicationCommand.Recovery || ApplicationCommand.RecoverBackup)
        {
            Logger?.LogInformation("进入恢复模式");
            if (File.Exists(startupCountFilePath))
            {
                File.Delete(startupCountFilePath);
            }
            
            var recoveryWindow = new RecoveryWindow
            {
                OpenBackupOnStartup = ApplicationCommand.RecoverBackup
            };
            recoveryWindow.Show();
            transaction.Finish();
            return true;
        }

        await File.WriteAllTextAsync(startupCountFilePath, startupCount.ToString());
        AppDomain.CurrentDomain.ProcessExit += CurrentDomainOnProcessExit;
        return false;
    }

    private void RunPreHostPreparations(ISpan spanPreInit)
    {
        var spanProcessUpdate = spanPreInit.StartChild("startup-process-update");
        
        if (ApplicationCommand.UpdateDeleteTarget != null)
        {
            //MessageBox.Show($"Update DELETE {ApplicationCommand.UpdateDeleteTarget}");
            UpdateService.RemoveUpdateTemporary(ApplicationCommand.UpdateDeleteTarget);
        }
        spanProcessUpdate.Finish();

        FileFolderService.CreateFolders();
        PluginService.ProcessPluginsInstall();
    }

    // 构建 DI 宿主并挂接生命周期与详细日志钩子
    private async Task BuildHostAsync(ISpan spanPreInit)
    {
        var spanHostBuilding = spanPreInit.StartChild("startup-host-building");

        IAppHost.Host = Microsoft.Extensions.Hosting.Host
            .CreateDefaultBuilder()
            .UseContentRoot(System.OperatingSystem.IsAndroid() ? CommonDirectories.AppRootFolderPath : AppContext.BaseDirectory)
            .ConfigureServices(ConfigureServices)
            .Build();
        AppBase.CurrentLifetime = ClassIsland.Core.Enums.ApplicationLifetime.StartingOffline;
        Logger = GetService<ILogger<App>>();
        Logger.LogInformation("ClassFabric {}", AppVersionLong);
        if (App.ApplicationCommand.Diagnostic)
        {
            var diagService = GetService<DiagnosticService>();
            Logger.LogInformation("诊断模式已启用！");
            Logger.LogDebug("{DiagnosticMessage}", diagService.GetDiagnosticInfo());
        }
        foreach (var plugin in PluginService.PluginLoadedStatus.Where(p => p.LoadStatus == PluginLoadStatus.Error))
        {
            Logger.LogWarning("插件加载失败:{PluginName}({PluginID},{PluginVersion}):{PluginLoadException}", plugin.Manifest.Name,plugin.Manifest.Id, plugin.Manifest.Version, plugin.Exception);
        }
        Logger.LogInformation(
            PluginService.PluginLoadedStatus.Any(p => p.LoadStatus == PluginLoadStatus.Loaded) ? "此次会话已加载插件:{loadedPlugin}" : "此次会话没有加载插件。",
            string.Join(",", PluginService.PluginLoadedStatus.Where(p => p.LoadStatus == PluginLoadStatus.Loaded).Select(p => $"{p.Manifest.Name}({p.Manifest.Id},{p.Manifest.Version})"))
        );
        var lifetime = IAppHost.GetService<IHostApplicationLifetime>();
        lifetime.ApplicationStarted.Register(() => Logger.LogInformation("App started."));
        lifetime.ApplicationStopping.Register(() =>
        {
            Logger.LogInformation("App stopping.");
            Stop();
        });
        lifetime.ApplicationStopped.Register(() => Logger.LogInformation("App stopped."));
        lifetime.ApplicationStopping.Register(Stop);
        if (ApplicationCommand.Verbose)
        {
            AppDomain.CurrentDomain.FirstChanceException += (o, args) => Logger.LogTrace(args.Exception, "发生内部异常");
            AppDomain.CurrentDomain.AssemblyLoad += (o, args) => Logger.LogTrace("加载程序集：{AssemblyFullName} ({AssemblyLocation})", args.LoadedAssembly.FullName, args.LoadedAssembly.Location);
        }
#if DEBUG
        if (!System.OperatingSystem.IsAndroid())
        {
            MemoryProfiler.GetSnapshot("Host built");
        }
#endif
        spanHostBuilding.Finish();
        spanPreInit.Finish();
    }
    // 命令行指定 V1/V2 档案导入时，只打开迁移窗口完成导入就结束，不进入正常启动
    private async Task<bool> TryRunLegacyImportAsync()
    {
        if (string.IsNullOrWhiteSpace(ApplicationCommand.ImportV1) && string.IsNullOrWhiteSpace(ApplicationCommand.ImportV2))
            return false;
        var dtWindow = new DataTransferWindow()
        {
            ImportName = "ClassFabric"
        };
        dtWindow.Show();
        var entries = int.TryParse(ApplicationCommand.ImportEntries, out var r) ? r : 0;
        if (!string.IsNullOrWhiteSpace(ApplicationCommand.ImportV1))
        {
            await dtWindow.PerformClassIslandImport(ApplicationCommand.ImportV1, (ImportEntries)entries);
        }
        else
        {
            await dtWindow.PerformClassIsland2Import(ApplicationCommand.ImportV2, (ImportEntries)entries);
        }
        return true;
    }
    // 装载管理端与设置、启动闪屏/挂起检查/更新检查/档案加载，并处理欢迎窗口分支。
    // 返回 ShouldReturn=true 表示启动已在此分支内终止或转交（弹窗重启/完成欢迎等）。
    private async Task<(bool ShouldReturn, ISpan SpanLaunching)> LaunchCoreServicesAsync(ITransactionTracer transaction, bool isSystemSpeechSystemExist)
    {
        var spanLaunching = transaction.StartChild("startup-launching");
        var spanSetupMgmt = spanLaunching.StartChild("startup-setup-mgmt");
        var successSetupMgmt = await GetService<IManagementService>().SetupManagement();
        spanSetupMgmt.Finish();
        if (!successSetupMgmt)
        {
            Stop();
            return (true, spanLaunching);
        }
        var spanLoadingSettings = spanLaunching.StartChild("startup-loading-settings");
        var settingsService = GetService<SettingsService>();
        await settingsService.LoadSettingsAsync();
        Settings = settingsService.Settings;
        GetService<ThemeService>().Initialize(settingsService);
        _ = IAppHost.TryGetService<IAccentPickerService>();
        Settings.IsSystemSpeechSystemExist = isSystemSpeechSystemExist;
        Settings.DiagnosticStartupCount++;

        // 记录 MLE
        if (ApplicationCommand.PrevSessionMemoryKilled)
        {
            Settings.DiagnosticMemoryKillCount++;
            Settings.DiagnosticLastMemoryKillTime = DateTime.Now;
            #if !DEBUG
            Logger.LogWarning($"上次会话因 MLE 结束。MemoryKillCount={Settings.DiagnosticMemoryKillCount}");
            #endif
        }
        spanLoadingSettings.Finish();

        CurrentLifetime = Core.Enums.ApplicationLifetime.StartingOnline;
        Logger.LogInformation("初始化应用。");
        if (Settings.IsSplashEnabled)
        {
            await GetService<ISplashService>().StartSplash();
        }

        // 提前初始化好音频服务，防止在其他地方出现重复初始化的问题
        IAppHost.GetService<IAudioService>();

        IThemeService.IsTransientDisabled = Settings.AnimationLevel < 1;
        IThemeService.IsWaitForTransientDisabled = Settings.IsWaitForTransientDisabled;
        IThemeService.AnimationLevel = Settings.AnimationLevel;
        GetService<ISplashService>().CurrentProgress = 30;
        GetService<ISplashService>().SetDetailedStatus(ClassIsland.Assets.Localization.Main.Localization.StartingHangCheckService);

        var spanStartHangService = spanLaunching.StartChild("startup-start-hang-service");
        GetService<IHangService>();
        spanStartHangService.Finish();

        GetService<ISplashService>().SetDetailedStatus(ClassIsland.Assets.Localization.Main.Localization.CreatingTaskbarIcon);
        var spanCreateTaskbarIcon = spanLaunching.StartChild("startup-create-taskbar-icon");

        if (!ApplicationCommand.Quiet)  // 在静默启动时不进行更新相关操作
        {
            GetService<ISplashService>().SetDetailedStatus(ClassIsland.Assets.Localization.Main.Localization.StartingUpdateService);
            var spanCheckUpdate = spanLaunching.StartChild("startup-process-update");
            var r = await GetService<UpdateService>().AppStartup();
            spanCheckUpdate.Finish();
            if (r)
            {
                await GetService<ISplashService>().EndSplash();
                return (true, spanLaunching);
            }
        }
        GetService<ISplashService>().CurrentProgress = 45;

        GetService<ISplashService>().SetDetailedStatus(ClassIsland.Assets.Localization.Main.Localization.LoadingProfile);
        try
        {
            await GetService<IProfileService>().LoadProfileAsync();
        }
        catch (ProfileLoadException exception)
        {
            _isProfileLoadFailed = true;
            await GetService<ISplashService>().EndSplash();
            var isManaged = GetService<IManagementService>().IsManagementEnabled;
            var recovery = new ProfileRecoveryViewModel(
                isManaged ? "_management-profile.json" : Settings.SelectedProfile,
                isManaged, exception is ProfileDowngradeException,
                GetService<SettingsService>(), GetService<ILogger<ProfileRecoveryViewModel>>());
            await new ProfileRecoveryWindow(recovery).ShowModal();
            if (recovery.RestoreBackupRequested)
                Restart(["-m", "--recovery", "--recover-backup"]);
            else if (recovery.ResultProfile != null)
                Restart();
            else
                Stop();
            return (true, spanLaunching);
        }
        GetService<IWeatherService>();
        GetService<IExactTimeService>();
        await GetService<IComponentsService>().LoadManagementConfig();

        if (ApplicationCommand.Diagnostic)
        {
            await GetService<DiagnosticService>().ExportDiagnosticData(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), $"ClassFabric_DiagnosticData_{DateTime.Now:yy-MMM-dd_HH-mm-ss}.zip"), false);
        }
        _ = IAppHost.Host.StartAsync();
        IAppHost.GetService<IPluginMarketService>().LoadPluginSource();

        if (!Settings.IsWelcomeWindowShowed || ApplicationCommand.Refreshing || ApplicationCommand.Onboarding)
        {
            if (Settings.IsSplashEnabled)
            {
                await GetService<ISplashService>().EndSplash();
            }

            if (System.OperatingSystem.IsLinux() && GlobalStorageService.GetValue("IgnoreQtScaling") != "1")
            {
                var dialog = new FATaskDialog()
                {
                    Title = "ClassFabric",
                    Header = ClassIsland.Assets.Localization.Main.Localization.ScaleQuestionHeader,
                    Content = ClassIsland.Assets.Localization.Main.Localization.ScaleQuestionContent,
                    XamlRoot = GetRootWindow(),
                    Buttons =
                    [
                        new FATaskDialogButton(ClassIsland.Assets.Localization.Main.Localization.ScaleNormalButton, false),
                        new FATaskDialogButton(ClassIsland.Assets.Localization.Main.Localization.ScaleAbnormalButton, true)
                    ],
                };
                var r = await dialog.ShowAsync();
                if (Equals(r, true))
                {
                    GlobalStorageService.SetValue("IgnoreQtScaling", "1");
                    Restart();
                    return (true, spanLaunching);
                }
            }

            var w = IAppHost.GetService<WelcomeWindow>();
            if (ApplicationCommand.Refreshing)
            {
                w.SetWelcomeExperience(true, ApplicationCommand.Onboarding, true);
            }
            await w.ShowModal();
            if (w is { IsOnboarding: true, ViewModel.IsManuallyRestarted: false })
            {
                if (!w.ViewModel.IsWizardCompleted)
                {
                    Stop();
                }
                else
                {
                    Settings.IsWelcomeWindowShowed = true;
                    Restart();
                }
                return (true, spanLaunching);
            }

            if (w.ViewModel.IsManuallyRestarted)
            {
                return (true, spanLaunching);
            }
        }
        return (false, spanLaunching);
    }

    // 主窗口初始化与启动收尾：URI 导航、IPC 联合、自动备份、更新完成提示与刷新服务
    private async Task InitializeMainWindowAndServicesAsync(ITransactionTracer transaction, ISpan spanLaunching, string startupCountFilePath, bool isDesktop)
    {
        // 如果不是开发构建，则自动重置部分可能影响使用的调试选项
        #if !DEBUG
        Settings.IsMainWindowDebugEnabled = false;
        #endif

        var spanLoadMainWindow = spanLaunching.StartChild("span-loading-mainWindow");
        Logger.LogInformation("正在初始化 MainWindow。");
        GetService<ISplashService>().SetDetailedStatus(ClassIsland.Assets.Localization.Main.Localization.StartingMainWindowServices);
        GetService<ISplashService>().CurrentProgress = 55;
#if DEBUG
        if (!System.OperatingSystem.IsAndroid())
            MemoryProfiler.GetSnapshot("Pre MainWindow init");
#endif
        if (isDesktop)
        {
            var mw = GetService<MainWindow>();
            MainWindow = mw;
            mw.StartupCompleted += (o, args) => PostStartup(spanLoadMainWindow, transaction, startupCountFilePath);
            GetService<ISplashService>().CurrentProgress = 80;
            GetService<ISplashService>().SetDetailedStatus(ClassIsland.Assets.Localization.Main.Localization.InitializingMainWindowStep2);
#if DEBUG
        if (!System.OperatingSystem.IsAndroid())
            MemoryProfiler.GetSnapshot("Pre MainWindow show");
#endif
            if (!Design.IsDesignMode)
            {
                mw.Show();
            }
        }

        GetService<IWindowRuleService>();
        GetService<SignalTriggerHandlerService>();

        // 注册 uri 导航
        var uriNavigationService = GetService<IUriNavigationService>();
        uriNavigationService.HandleAppNavigation("test", args => _ = CommonTaskDialogs.ShowDialog(ClassIsland.Assets.Localization.Main.Localization.DebugNavigationTitle, $"{args.Uri}"));
        uriNavigationService.HandleAppNavigation("settings", args => GetService<SettingsWindowNew>().OpenUri(args.Uri));
        uriNavigationService.HandleAppNavigation("profile", args => GetService<ProfileSettingsWindow>().Open(args.Uri));
        uriNavigationService.HandleAppNavigation("helps", args => uriNavigationService.Navigate(new Uri("https://cf.ansoukin.top/docs/")));
        // uriNavigationService.HandleAppNavigation("profile/import-excel", args => GetService<ExcelImportWindow>().Show());
        // uriNavigationService.HandleAppNavigation("config-errors", args => GetService<ConfigErrorsWindow>().ShowDialog());

        GetService<IIpcService>().IpcProvider.CreateIpcJoint<IFooService>(new FooService());
        try
        {
            await App.GetService<FileFolderService>().ProcessAutoBackupAsync();
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "无法创建自动备份。");
        }

        if (PendingBackupRestoreHelper.LastOutcome is { } restoreOutcome)
        {
            PendingBackupRestoreHelper.ClearOutcome();
            try
            {
                if (restoreOutcome.Success)
                {
                    await PlatformServices.DesktopToastService.ShowToastAsync(
                        ClassIsland.Assets.Localization.SettingsPage.Storage.Localization.WebDavRestoreCompletedToastTitle,
                        string.Format(
                            ClassIsland.Assets.Localization.SettingsPage.Storage.Localization.WebDavRestoreCompletedToastBodyFmt,
                            restoreOutcome.SourceLabel));
                }
                else
                {
                    Logger.LogWarning("WebDAV 冷恢复失败（来源：{Source}，已回滚：{RolledBack}，已过期：{Expired}）：{Error}",
                        restoreOutcome.SourceLabel, restoreOutcome.RolledBack, restoreOutcome.Expired, restoreOutcome.ErrorMessage);
                    var snapshotName = string.IsNullOrWhiteSpace(restoreOutcome.PreRestoreSnapshotPath)
                        ? null
                        : Path.GetFileName(restoreOutcome.PreRestoreSnapshotPath);
                    string failBody;
                    if (restoreOutcome.Expired)
                    {
                        failBody = ClassIsland.Assets.Localization.SettingsPage.Storage.Localization.WebDavRestoreExpiredToastBody;
                    }
                    else if (restoreOutcome.RolledBack && snapshotName != null)
                    {
                        failBody = string.Format(
                            ClassIsland.Assets.Localization.SettingsPage.Storage.Localization.WebDavRestoreFailedRolledBackToastBodyFmt,
                            snapshotName);
                    }
                    else if (snapshotName != null)
                    {
                        failBody = string.Format(
                            ClassIsland.Assets.Localization.SettingsPage.Storage.Localization.WebDavRestoreFailedWithSnapshotToastBodyFmt,
                            snapshotName);
                    }
                    else
                    {
                        failBody = ClassIsland.Assets.Localization.SettingsPage.Storage.Localization.WebDavRestoreFailedToastBody;
                    }

                    await PlatformServices.DesktopToastService.ShowToastAsync(
                        ClassIsland.Assets.Localization.SettingsPage.Storage.Localization.WebDavRestoreFailedToastTitle,
                        failBody);
                }
            }
            catch (Exception ex)
            {
                Logger.LogWarning(ex, "展示 WebDAV 冷恢复结果通知失败。");
            }
        }

        if (ApplicationCommand.UpdateDeleteTarget != null)
        {
            GetService<SettingsService>().Settings.LastUpdateStatus = UpdateStatus.UpToDate;
            var content = new DesktopToastContent()
            {
                Title = ClassIsland.Assets.Localization.Main.Localization.UpdateCompletedToastTitle,
                Body = string.Format(ClassIsland.Assets.Localization.Main.Localization.UpdateCompletedToastBody, AppVersion),
                Buttons =
                {
                    {
                        ClassIsland.Assets.Localization.Main.Localization.ViewChangelogButton,
                        () => uriNavigationService.NavigateWrapped(new Uri("classisland://app/settings/update"))
                    }
                }
            };
            content.Activated += (_, _) =>
                uriNavigationService.NavigateWrapped(new Uri("classisland://app/settings/update"));
            await PlatformServices.DesktopToastService.ShowToastAsync(content);
        }

        var needsStop = await IAppHost.GetService<IRefreshingService>().Initialize();
        if (needsStop)
        {
            Stop();
            return;
        }

        if (!isDesktop)
        {
            PostStartup(spanLoadMainWindow, transaction, startupCountFilePath);
            var mv = GetService<MainView>();
            mv.Show();
        }
    }

    /// <summary>
    /// 将对话框中的指定按钮渲染为危险色，用于"我就要运行"这类需要用户明确承担风险的按钮。
    /// FATaskDialog 不提供按钮外观属性，按钮宿主由 FluentAvalonia 在模板中生成，
    /// 因此这里通过对话框局部样式改写按钮模板根元素的背景与前景，并在悬停、按下时保持红色。
    /// </summary>
    /// <param name="dialog">要应用样式的对话框。</param>
    /// <param name="button">要渲染为危险色的按钮。</param>
    private void ApplyDangerButtonStyle(FATaskDialog dialog, FATaskDialogButton button)
    {
        var background = this.TryGetResource("SystemFillColorCriticalBrush", null, out var brush) && brush is IBrush critical
            ? critical
            : new SolidColorBrush(Color.FromRgb(0xC4, 0x2B, 0x1C));
        var foreground = Brushes.White;

        // 生成的按钮宿主会把对应的 FATaskDialogButton 作为 DataContext，据此定位目标宿主
        var buttonHost = Selectors.Is(null, typeof(FATaskDialogButtonHost))
            .PropertyEquals(StyledElement.DataContextProperty, button);

        void AddDangerStyle(Selector host)
        {
            dialog.Styles.Add(new Style()
            {
                Selector = host.Template().OfType<Border>().Name("Root"),
                Setters =
                {
                    new Setter(Border.BackgroundProperty, background),
                    new Setter(Border.BorderBrushProperty, background),
                    new Setter(TextElement.ForegroundProperty, foreground)
                }
            });
        }

        AddDangerStyle(buttonHost);
        AddDangerStyle(buttonHost.Class(":pointerover"));
        AddDangerStyle(buttonHost.Class(":pressed"));
    }

    private void PostStartup(ISpan spanLoadMainWindow, ITransactionTracer transaction, string startupCountFilePath)
    {
        GetService<ISplashService>().CurrentProgress = 98;
        GetService<ISplashService>().SetDetailedStatus(ClassIsland.Assets.Localization.Main.Localization.PostStartupOperations);
        // 由于在应用启动时调用 WMI 会导致无法使用触摸，故在应用启动完成后再获取设备统计信息。
        // https://github.com/dotnet/wpf/issues/9752
        if (IsSentryEnabled)
        {
            DiagnosticService.GetDeviceInfo(out var name, out var vendor);
            SentrySdk.ConfigureScope(s =>
            {
                s.SetTag("deviceDesktop.name", name);
                s.SetTag("deviceDesktop.vendor", vendor);
            });
        }
        AppStarted?.Invoke(this, EventArgs.Empty);
        GetService<IIpcService>().IpcProvider.StartServer();
        GetService<IIpcService>().JsonRoutedProvider.StartServer();
        spanLoadMainWindow.Finish();
        transaction.Finish();
        SentrySdk.ConfigureScope(s => s.Transaction = null);
        GetService<IAutomationService>();
        GetService<IRulesetService>().NotifyStatusChanged();
        File.Delete(startupCountFilePath);
        if (ConfigureFileHelper.Errors.FirstOrDefault(x => x.Critical) != null)
        {
            PlatformServices.DesktopToastService.ShowToastAsync(ClassIsland.Assets.Localization.Main.Localization.ConfigCorruptedToastTitle, ClassIsland.Assets.Localization.Main.Localization.ConfigCorruptedToastBody, () => GetService<IUriNavigationService>().NavigateWrapped(new Uri("classisland://app/config-errors")));
        }
        if (Settings.CorruptPluginsDisabledLastSession)
        {
            Settings.CorruptPluginsDisabledLastSession = false;
            var content = new DesktopToastContent()
            {
                Title = ClassIsland.Assets.Localization.Main.Localization.CorruptPluginsDisabledToastTitle,
                Body = ClassIsland.Assets.Localization.Main.Localization.CorruptPluginsDisabledToastBody,
                Buttons =
                {
                    {
                        ClassIsland.Assets.Localization.Main.Localization.OpenPluginSettingsButton,
                        () => GetService<IUriNavigationService>()
                            .NavigateWrapped(new Uri("classisland://app/settings/classisland.plugins"))
                    },
                    {
                        ClassIsland.Assets.Localization.Main.Localization.ManagePluginBehaviorButton,
                        () => GetService<IUriNavigationService>()
                            .NavigateWrapped(new Uri("classisland://app/settings/general"))
                    }
                }
            };
            content.Activated += (_, _) => GetService<IUriNavigationService>()
                .NavigateWrapped(new Uri("classisland://app/settings/classisland.plugins"));
            PlatformServices.DesktopToastService.ShowToastAsync(content);
        }

        if (Settings.IsSplashEnabled)
        {
            App.GetService<ISplashService>().EndSplash();
        }
        if (IAppHost.TryGetService<IManagementService>() is IManagementService { IsManagementEnabled: true, Connection: ManagementServerConnection connection })
        {
            connection.LogAuditEvent(AuditEvents.AppStarted, new Empty());
        }
        _isStartedCompleted = true;
        AppBase.CurrentLifetime = ClassIsland.Core.Enums.ApplicationLifetime.Running;
        if (ApplicationCommand.ImportComplete)
        {
            var dtWindow = new DataTransferWindow()
            {
                ImportName = "ClassFabric"
            };
            dtWindow.Show();
            dtWindow.ImportComplete(ApplicationCommand.ImportV1Complete);
        }
    }

    private void CreatePhonyRootWindow()
    {
        var prw = new Window()
        {
            Width = 1,
            Height = 1,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowActivated = false,
            WindowDecorations = WindowDecorations.None,
            ShowInTaskbar = false,
            Background = Brushes.Transparent,
            TransparencyLevelHint = [ WindowTransparencyLevel.Transparent ],
            Title = "PhonyRootWindow"
        };
        PhonyRootWindow = prw;
        prw.Closing += (sender, args) =>
        {
            if (args.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown)
            {
                return;
            }
            args.Cancel = true;
        };
        prw.Show();
    }


    private ISpeechService GetSpeechService(IServiceProvider provider)
    {
        try
        {
            var service = IAppHost.Host?.Services.GetKeyedService<ISpeechService>(Settings.SelectedSpeechProvider);
            if (service == null)
            {
                throw new InvalidOperationException($"语音提供方 {Settings.SelectedSpeechProvider} 未注册");
            }
            return service;
        }
        catch (Exception e)
        {
            Logger?.LogError(e, "无法初始化语音提供方 {}", Settings.SelectedSpeechProvider);
        }
        return new BlankSpeechService();

    }

    // private void UriNavigationCommandExecuted(object sender, ExecutedRoutedEventArgs e)
    // {
    //     var uri = "";
    //     if (e.Parameter is string uriRaw)
    //     {
    //         uri = uriRaw;
    //     }
    //
    //     //if (sender is Hyperlink hyperlink)
    //     //{
    //     //    uri = hyperlink.GetHref();
    //     //}
    //     try
    //     {
    //         IAppHost.GetService<IUriNavigationService>().NavigateWrapped(new Uri(uri));
    //     }
    //     catch (Exception ex)
    //     {
    //         Logger?.LogError(ex, "无法导航到 {}", uri);
    //         CommonDialog.ShowError($"无法导航到 {uri}：{ex.Message}");
    //     }
    // }

    private async Task ProcessInstanceExisted()
    {
        var dialog = new FATaskDialog()
        {
            Title = ClassIsland.Assets.Localization.Main.Localization.AppAlreadyRunningTitle,
            Content = ClassIsland.Assets.Localization.Main.Localization.AppAlreadyRunningContent1 +Environment.NewLine+Environment.NewLine+
                      ClassIsland.Assets.Localization.Main.Localization.AppAlreadyRunningContent2,
            XamlRoot = GetRootWindow(),
            Buttons =
            [
                new FATaskDialogButton(ClassIsland.Assets.Localization.Main.Localization.CancelButton, false)
            ],
            Commands =
            [
                new FATaskDialogCommand()
                {
                    DialogResult = true,
                    ClosesOnInvoked = true,
                    Text = ClassIsland.Assets.Localization.Main.Localization.RestartCurrentInstanceCommand,
                    Description = ClassIsland.Assets.Localization.Main.Localization.RestartCurrentInstanceDescription,
                    IconSource = new FluentIconSource("\ue0bd"),
                }
            ]
        };
        var r = await dialog.ShowAsync();
        if (!Equals(r, true))
        {
            return;
        }
        try
        {
            var proc = Process.GetProcessesByName(System.OperatingSystem.IsWindows()
                ? Path.GetFileNameWithoutExtension(Environment.ProcessPath)
                : Environment.ProcessPath?.Replace(".dll", ""))
                .Where(x=>x.Id != Environment.ProcessId);
            foreach (var i in proc)
            {
                i.Kill(true);
            }

            Process.Start(new ProcessStartInfo(Environment.ProcessPath ?? "")
            {
                ArgumentList = { "-m" }
            });
        }
        catch (Exception e)
        {
            await CommonTaskDialogs.ShowDialog(ClassIsland.Assets.Localization.Main.Localization.RestartFailedTitle, ClassIsland.Assets.Localization.Main.Localization.RestartFailedBody+Environment.NewLine+Environment.NewLine+$"{e.Message}");
        }
    }

    public static void ReleaseLock()
    {
        var app = (App)Application.Current!;
        app.Mutex?.ReleaseMutex();
    }

    /// <summary>
    /// 停止主应用程序并进行必要的清理。
    /// </summary>
    public override void Stop()
    {
        if (CurrentLifetime == ClassIsland.Core.Enums.ApplicationLifetime.Stopping)
        {
            return;
        }
        _ = Dispatcher.UIThread.InvokeAsync(() =>
        {
            // 档案加载失败时，主服务尚未初始化，退出时不能为执行清理而创建它们。
            var partial = CurrentLifetime < Core.Enums.ApplicationLifetime.StartingOnline || _isProfileLoadFailed;
            CurrentLifetime = ClassIsland.Core.Enums.ApplicationLifetime.Stopping;
            Logger?.LogInformation("正在停止应用");
            try
            {
                if (IAppHost.TryGetService<IManagementService>() is { IsManagementEnabled: true, Connection: ManagementServerConnection connection })
                {
                    connection.LogAuditEvent(AuditEvents.AppExited, new Empty());
                }
                AppStopping?.Invoke(this, EventArgs.Empty);
                if (!partial)
                {
                    IAppHost.Host?.Services.GetService<ILessonsService>()?.StopMainTimer();
                    IAppHost.Host?.StopAsync(TimeSpan.FromSeconds(5));
                    IAppHost.Host?.Services.GetService<SettingsService>()?.SaveSettings("停止当前应用程序。");
                    IAppHost.Host?.Services.GetService<IAutomationService>()?.SaveConfig("停止当前应用程序。");
                    IAppHost.Host?.Services.GetService<IProfileService>()?.SaveProfile();
                    IAppHost.Host?.Services.GetService<IComponentsService>()?.SaveConfig();
                }
                if (PlatformServices.WindowPlatformService is IDisposable d)
                {
                    d.Dispose();
                }
                if (PlatformServices.DesktopToastService is IDisposable toastService)
                {
                    toastService.Dispose();
                }
            }
            catch (Exception exception)
            {
                Logger?.LogError(exception, "停止应用时清理失败");
            }
            finally
            {
                PlatformServices.AppLifetimeService.Shutdown();
            }
            try
            {
                //ReleaseLock();
            }
            catch (Exception e)
            {
                Logger?.LogError(e, "无法释放 Mutex。");
            }
        });
    }

    // 2.0 不再发布资源裁剪版本，此方法恒返回 false
    public override bool IsAssetsTrimmed() => false;
    public override event EventHandler? AppStarted;
    public override event EventHandler? AppStopping;

    public override void Restart(bool quiet=false)
    {
        if (quiet)
        {
            Restart(["-m", "-q"]);
        }
        else
        {
            Restart(["-m"]);
        }

    }

    public override void Restart(string[] parameters)
    {
        Restart(parameters, false);
    }
    
    public override void Restart(string[] parameters, bool restartToLauncher)
    {
        PlatformServices.AppLifetimeService.Restart(parameters, restartToLauncher);
        Stop();
    }

    private void NativeMenuItemOpenAbout_OnClick(object? sender, EventArgs e)
    {
        if (CurrentLifetime != Core.Enums.ApplicationLifetime.Running || !Settings.IsWelcomeWindowShowed)
        {
            return;
        }
        IAppHost.GetService<SettingsWindowNew>().Open("about");
    }

    private void NativeMenuItemExit_OnClick(object? sender, EventArgs e)
    {
        Stop();
    }
}


