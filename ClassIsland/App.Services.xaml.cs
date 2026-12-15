using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Templates;
using Avalonia.Platform;
using ClassIsland.Controls;
using ClassIsland.Controls.ActionSettingsControls;
using ClassIsland.Controls.AttachedSettingsControls;
using ClassIsland.Controls.AuthorizeProvider;
using ClassIsland.Controls.Components;
using ClassIsland.Controls.EditMode;
using ClassIsland.Controls.NotificationEffects;
using ClassIsland.Controls.NotificationProviders;
using ClassIsland.Controls.ProfileTransferProviders;
using ClassIsland.Controls.RuleSettingsControls;
using ClassIsland.Controls.SpeechProviderSettingsControls;
using ClassIsland.Controls.TriggerSettingsControls;
using ClassIsland.Controls.ActionSettingsControls.SystemTools;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Abstractions.Services.Management;
using ClassIsland.Core.Abstractions.Services.Metadata;
using ClassIsland.Core.Abstractions.Services.SpeechService;
using ClassIsland.Core.Controls.Ruleset;
using ClassIsland.Core.Enums.Profile;
using ClassIsland.Core.Extensions.Registry;
using ClassIsland.Core.Helpers;
using ClassIsland.Core.Models.Logging;
using ClassIsland.Core.Models.Ruleset;
using ClassIsland.Core.Models.XamlTheme;
using ClassIsland.Core.Services.Registry;
using ClassIsland.Helpers.ProfileTransferHelpers;
using ClassIsland.Models.Actions;
using ClassIsland.Models.Automation.Triggers;
using ClassIsland.Models.Rules;
using ClassIsland.Platforms.Abstraction;
using ClassIsland.Platforms.Abstraction.Services;
using ClassIsland.Services;
using ClassIsland.Services.Automation;
using ClassIsland.Services.WeatherProviders;
using ClassIsland.Services.AppUpdating;
using ClassIsland.Services.Automation.Actions;
using ClassIsland.Services.Automation.Actions.SystemTools;
using ClassIsland.Services.Automation.Triggers;
using ClassIsland.Services.Logging;
using ClassIsland.Services.SystemTools;
using ClassIsland.Services.Management;
using ClassIsland.Services.Metadata;
using ClassIsland.Services.NotificationProviders;
using ClassIsland.Services.SpeechService;
using ClassIsland.ViewModels;
using ClassIsland.ViewModels.EditMode;
using ClassIsland.ViewModels.SettingsPages;
using ClassIsland.Views;
using ClassIsland.Views.MainViewPages;
using ClassIsland.Views.SettingPages;
using ClassIsland.UltraCode;
using ClassIsland.UltraCode.Views;
using ClassIsland.UltraCodeShared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Logging.EventLog;
using Sentry;

namespace ClassIsland;

public partial class App
{
    internal Action<IServiceCollection>? ConfigurePlatformServices { get; set; }

    private void ConfigureServices(HostBuilderContext context, IServiceCollection services)
    {
        RegisterCoreServices(services);
        RegisterViewModelsAndViews(services);
        RegisterComponentsAndNotificationProviders(services);
        ConfigureLogging(services);
        RegisterAttachedSettings(services);
        RegisterAutomationExtensions(services);
        RegisterAuthSpeechWeatherTemplates(services);
        RegisterProfileTransfers(services);
        RegisterThemes(services);
        RegisterTutorialsAndEffects(services);
        RegisterPluginsOnStartup(context, services);
    }

    // ConfigureServices 原本 300 多行一口气注册全部服务，可读性差也不好定位；
    // 按注册职责拆成下面的私有方法。DI 同接口多注册按注册顺序解析（如 IWeatherProvider、ILoggerProvider），
    // 各段顺序与拆分前逐行一致，不要调换。

    private void RegisterCoreServices(IServiceCollection services)
    {
        ConfigurePlatformServices?.Invoke(services);
        services.AddSingleton<SettingsService>();
        services.AddSingleton<UpdateService>();
        services.AddSingleton<ITaskBarIconService, TaskBarIconService>();
        services.AddSingleton<INotificationHostService, NotificationHostService>();
        services.AddSingleton<INotificationWorkerService, NotificationWorkerService>();
        services.AddSingleton<ThemeService>();
        services.AddSingleton<IThemeService>(provider => provider.GetRequiredService<ThemeService>());
        services.AddSingleton<MiniInfoProviderHostService>();
        services.AddSingleton<IWeatherProvider, XiaomiWeatherProvider>();
        services.AddSingleton<IWeatherProvider, OpenWeatherProvider>();
        services.AddSingleton<IWeatherProvider, QWeatherProvider>();
        services.AddSingleton<IWeatherService, WeatherService>();
        services.AddSingleton<FileFolderService>();
        services.AddSingleton<IAttachedSettingsHostService, AttachedSettingsHostService>();
        services.AddSingleton<IProfileService, ProfileService>();
        services.AddSingleton<ISplashService, SplashService>();
        services.AddSingleton<IHangService, HangService>();
        services.AddSingleton<ConsoleService>();
        //services.AddHostedService<BootService>();
        services.AddSingleton<DiagnosticService>();
        services.AddSingleton<IManagementService, ManagementService>();
        services.AddSingleton<AppLogService>();
        services.AddSingleton<IComponentsService, ComponentsService>();
        services.AddSingleton<ILessonsService, LessonsService>();
        services.AddSingleton<IUriNavigationService, UriNavigationService>();
        services.AddHostedService<MemoryWatchDogService>();
        services.AddSingleton<IPluginService, PluginService>();
        services.AddSingleton<IPluginMarketService, PluginMarketService>();
        services.AddSingleton<IRulesetService, RulesetService>();
        services.AddSingleton<IActionService, ActionService>();
        services.AddSingleton<IWindowRuleService, WindowRuleService>();
        services.AddSingleton<IAutomationService, AutomationService>();
        services.AddSingleton<ISpeechService>(GetSpeechService);
        services.AddSingleton<IExactTimeService, ExactTimeService>();
        //services.AddSingleton(typeof(ApplicationCommand), ApplicationCommand);
        services.AddSingleton<IProfileAnalyzeService, ProfileAnalyzeService>();
        services.AddSingleton<IIpcService, IpcService>();
        services.AddSingleton<IAuthorizeService, AuthorizeService>();
        services.AddSingleton<UriTriggerHandlerService>();
        services.AddSingleton<SignalTriggerHandlerService>();
        services.AddSingleton<TrayMenuTriggerHandlerService>();
        services.AddSingleton<IAnnouncementService, AnnouncementService>();
        services.AddSingleton<ILocationService>(PlatformServices.LocationService);
        services.AddSingleton<IXamlThemeService, XamlThemeService>();
        services.AddSingleton<IAudioService, AudioService>();
        services.AddSingleton<ITutorialService, TutorialService>();
        services.AddSingleton<IRefreshingService, RefreshingService>();
        // 信号目录：设置界面查询广播信号与收到信号触发器的对应关系，只读展示用。
        services.AddSingleton<ISignalCatalog, SignalCatalog>();
    }

    private void RegisterViewModelsAndViews(IServiceCollection services)
    {
        // ViewModels
        services.AddTransient<ProfileSettingsViewModel>();
        services.AddTransient<DevPortalViewModel>();
        services.AddTransient<AppLogsViewModel>();
        services.AddTransient<WelcomeViewModel>();
        services.AddTransient<ClassChangingViewModel>();
        services.AddTransient<DataTransferViewModel>();
        services.AddTransient<ScreenshotHelperViewModel>();
        services.AddTransient<EditModeViewModel>();
        services.AddTransient<TutorialEditorViewModel>();
        services.AddTransient<TutorialCenterViewModel>();
        services.AddTransient<MainViewViewModel>();
        services.AddSingleton<ClassIsland.Models.HomeDateSelectionState>();
        // ViewModels/SettingsPages
        services.AddTransient<GeneralSettingsViewModel>();
        services.AddTransient<InterfaceSettingsViewModel>();
        services.AddTransient<ClockSettingsViewModel>();
        services.AddTransient<AdvancedSettingsViewModel>();
        services.AddTransient<AboutSettingsViewModel>();
        services.AddTransient<AppearanceSettingsViewModel>();
        services.AddTransient<ComponentsSettingsViewModel>();
        services.AddTransient<NotificationSettingsViewModel>();
        services.AddTransient<WindowSettingsViewModel>();
        services.AddTransient<WeatherSettingsViewModel>();
        services.AddTransient<AutomationSettingsViewModel>();
        services.AddTransient<PluginsSettingsPageViewModel>();
        services.AddTransient<StorageSettingsViewModel>();
        services.AddTransient<ErrorSettingsViewModel>();
        services.AddTransient<ThemesSettingsViewModel>();
        services.AddTransient<UpdateSettingsPageViewModel>();
        services.AddTransient<DebugPageViewModel>();
        services.AddTransient<RefreshingSettingsViewModel>();
        // Views
        services.AddSingleton<ITopmostEffectPlayer, PhonyTopmostEffectPlayer>();
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime)
        {
            services.AddTransient<ITopmostEffectPlayer>(x => x.GetRequiredService<TopmostEffectWindow>());
            services.AddSingleton<TopmostEffectWindow>();
        }
        services.AddSingleton<MainWindow>();
        // services.AddTransient<SplashWindowBase, SplashWindow>();
        // services.AddTransient<FeatureDebugWindow>();
        services.AddSingleton<AppLogsWindow>();
        services.AddTransientView<SettingsWindowNew>();
        services.AddTransientView<ProfileSettingsWindow>();
        services.AddTransient<ClassPlanDetailsWindow>();
        services.AddTransient<WindowRuleDebugWindow>();
        // services.AddTransient<ConfigErrorsWindow>();
        services.AddTransient<TimeAdjustmentWindow>();
        // services.AddTransient<ExcelExportWindow>();
        services.AddTransient<DevPortalWindow>();
        services.AddTransient<WelcomeWindow>();
        services.AddTransient<DataTransferWindow>();
        services.AddTransient<ScreenshotHelperWindow>();
        services.AddTransient<EditModeView>();
        services.AddTransient<TutorialEditorWindow>();
        services.AddSingleton<TutorialCenterWindow>();
        services.AddTransient<TutorialControllerWindow>();
        services.AddTransient<ISplashProvider, SplashWindow>();
        services.AddTransient<MainView>();
        services.AddMainViewPage<TodayMainViewPage>();
        services.AddMainViewPage<WeekMainViewPage>();
        services.AddMainViewPage<MoreMainViewPage>();
        // 设置页面分组
        services.AddSettingsPageGroup("classisland.general", "\uef27", Assets.Localization.SettingsPage.Localization.GroupGeneral);
        services.AddSettingsPageGroup("classisland.mainwindow", "\uec85", Assets.Localization.SettingsPage.Localization.GroupMainWindow);
        // 设置页面
        services.AddSettingsPage<GeneralSettingsPage>();
        services.AddSettingsPage<InterfaceSettingsPage>();
        services.AddSettingsPage<ClockSettingsPage>();
        services.AddSettingsPage<StorageSettingsPage>();
        services.AddSettingsPage<PrivacySettingsPage>();
        services.AddSettingsPage<RefreshingSettingsPage>();
        services.AddSettingsPage<AdvancedSettingsPage>();
        if (System.OperatingSystem.IsAndroid() || IsDevelopmentBuild)
        {
            services.AddSettingsPage<RealtimeNotificationSettingsPage>();
            services.AddTransient<RealtimeNotificationSettingsViewModel>();
        }
        services.AddSettingsPage<ComponentsSettingsPage>();
        services.AddSettingsPage<AppearanceSettingsPage>();
        services.AddSettingsPage<NotificationSettingsPage>();
        services.AddSettingsPage<WindowSettingsPage>();
        services.AddSettingsPage<WeatherSettingsPage>();
        services.AddSettingsPage<AutomationSettingsPage>();
        if (UpdateService.AllowedPackageTypes.Contains(PackagingType))
        {
            services.AddSettingsPage<UpdateSettingsPage>();
        }
        services.AddSettingsPage<PluginsSettingsPage>();
        services.AddSettingsPage<ThemesSettingsPage>();
        services.AddSettingsPage<TestSettingsPage>();
        services.AddSettingsPage<DebugPage>();
        // services.AddSettingsPage<DebugBrushesSettingsPage>();
        services.AddSettingsPage<AboutSettingsPage>();
        services.AddSettingsPage<ManagementSettingsPage>();
        services.AddSettingsPage<ManagementCredentialsSettingsPage>();
        services.AddSettingsPage<ManagementPolicySettingsPage>();
        services.AddSettingsPage<ErrorSettingsPage>();
        services.AddSettingsPage<SettingsNavigationPage>();
        LocalizeRegisteredSettingsPages();
    }

    private static void LocalizeRegisteredSettingsPages()
    {
        foreach (var info in SettingsWindowRegistryService.Registered)
        {
            var localized = info.Id switch
            {
                "general" => Assets.Localization.SettingsPage.Localization.General_string,
                "interface" => Assets.Localization.SettingsPage.Localization.Interface_string,
                "clock" => Assets.Localization.SettingsPage.Localization.Clock_string,
                "storage" => Assets.Localization.SettingsPage.Localization.Storage_string,
                "privacy" => Assets.Localization.SettingsPage.Localization.Privacy_string,
                "refreshing" => Assets.Localization.SettingsPage.Localization.Refreshing_string,
                "advanced" => Assets.Localization.SettingsPage.Localization.Advanced_string,
                "realtime-notifications" => Assets.Localization.SettingsPage.Localization.RealtimeNotification_string,
                "components" => Assets.Localization.SettingsPage.Localization.Components_string,
                "appearance" => Assets.Localization.SettingsPage.Localization.Appearance_string,
                "notification" => Assets.Localization.SettingsPage.Localization.Notification_string,
                "window" => Assets.Localization.SettingsPage.Localization.Window_string,
                "weather" => Assets.Localization.SettingsPage.Localization.Weather_string,
                "automation" => Assets.Localization.SettingsPage.Localization.Automation_string,
                "update" => Assets.Localization.SettingsPage.Localization.Update_string,
                "classisland.plugins" => Assets.Localization.SettingsPage.Localization.Plugins_string,
                "classisland.themes" => Assets.Localization.SettingsPage.Localization.Theme_string,
                "about" => Assets.Localization.SettingsPage.Localization.About_string,
                "management" => Assets.Localization.SettingsPage.Localization.Management_string,
                "management.policy" => Assets.Localization.SettingsPage.Localization.ManagementPolicy_string,
                "management.credentials" => Assets.Localization.SettingsPage.Localization.ManagementCredentials_string,
                "_error" => Assets.Localization.SettingsPage.Localization.Error_string,
                SettingsNavigationPage.PageId => Assets.Localization.SettingsPage.Localization.SettingsDirectory_string,
                _ => null
            };
            if (!string.IsNullOrEmpty(localized))
            {
                info.Name = localized;
            }
        }
    }

    private void RegisterComponentsAndNotificationProviders(IServiceCollection services)
    {
        // 主界面组件
        services.AddComponent<TextComponent, TextComponentSettingsControl>();
        services.AddComponent<SeparatorComponent>();
        services.AddComponent<ScheduleComponent, ScheduleComponentSettingsControl>();
        services.AddComponent<DateComponent>();
        services.AddComponent<ClockComponent, ClockComponentSettingsControl>();
        services.AddComponent<WeatherComponent, WeatherComponentSettingsControl>();
        services.AddComponent<CountDownComponent, CountDownComponentSettingsControl>();
        services.AddComponent<SlideComponent, SlideComponentSettingsControl>();
        services.AddComponent<RollingComponent, RollingComponentSettingsControl>();
        services.AddComponent<GroupComponent>();
        services.AddComponent<StackComponent>();
        // 提醒提供方
        services.AddNotificationProvider<ClassNotificationProvider, ClassNotificationProviderSettingsControl>();
        services.AddNotificationProvider<AfterSchoolNotificationProvider, AfterSchoolNotificationProviderSettingsControl>();
        services.AddNotificationProvider<WeatherNotificationProvider, WeatherNotificationProviderSettingsControl>();
        services.AddNotificationProvider<ManagementNotificationProvider>();
        services.AddNotificationProvider<ActionNotificationProvider>();
        services.AddNotificationProvider<SystemToolsNotificationProvider>();
        // // Transients
        // services.AddTransient<ExcelImportWindow>();
        // services.AddTransient<WallpaperPreviewWindow>();
    }

    private void ConfigureLogging(IServiceCollection services)
    {
        // Logging
        services.AddLogging(builder =>
        {
            LogMaskingHelper.Rules.Add(new LogMaskRule(new(@"(latitude=)(\d*\.?\d*)"), 2));
            LogMaskingHelper.Rules.Add(new LogMaskRule(new(@"(longitude=)(\d*\.?\d*)"), 2));

            builder.AddFilter<EventLogLoggerProvider>(level => level >= LogLevel.Error);
            builder.AddConsoleFormatter<ClassIslandConsoleFormatter, ConsoleFormatterOptions>();
            builder.AddConsole(console => { console.FormatterName = "classisland"; });
            builder.AddSentry(o =>
            {
                o.InitializeSdk = false;
                o.MinimumBreadcrumbLevel = LogLevel.Information;
                o.EnableLogs = true;
                o.SetBeforeSendLog(log => log.Level < SentryLogLevel.Info ? null : log);
            });
            var debug = false;
#if DEBUG
            debug = true;
#endif
            if (ApplicationCommand.Verbose || debug)
            {
                builder.SetMinimumLevel(LogLevel.Trace);
            }
        });
        services.AddSingleton<ILoggerProvider, SentryLoggerProvider>();
        services.AddSingleton<ILoggerProvider, AppLoggerProvider>();
        services.AddSingleton<ILoggerProvider, FileLoggerProvider>();
    }

    private void RegisterAttachedSettings(IServiceCollection services)
    {
        // AttachedSettings
        services.AddAttachedSettingsControl<AfterSchoolNotificationAttachedSettingsControl>();
        services.AddAttachedSettingsControl<ClassNotificationAttachedSettingsControl>();
        if (System.OperatingSystem.IsAndroid())
        {
            services.AddAttachedSettingsControl<RealtimeNotificationAttachedSettingsControl>();
        }
        services.AddAttachedSettingsControl<LessonControlAttachedSettingsControl>();
        services.AddAttachedSettingsControl<WeatherNotificationAttachedSettingsControl>();
    }

    private void RegisterAutomationExtensions(IServiceCollection services)
    {
        // 触发器
        services.AddTrigger<RulesetChangedTrigger>();
        services.AddTrigger<SignalTrigger, SignalTriggerSettingsControl>();
        services.AddTrigger<UriTrigger, UriTriggerSettingsControl>();
        services.AddTrigger<TrayMenuTrigger, TrayMenuTriggerSettingsControl>();
        services.AddTrigger<CronTrigger, CronTriggerSettingsControl>();
        services.AddTrigger<AppStartupTrigger>();
        services.AddTrigger<AppStoppingTrigger>();
        services.AddTrigger<OnClassTrigger>();
        services.AddTrigger<OnBreakingTimeTrigger>();
        services.AddTrigger<OnAfterSchoolTrigger>();
        services.AddTrigger<CurrentTimeStateChangedTrigger>();
        services.AddTrigger<PreTimePointTrigger, PreTimePointTriggerSettingsControl>();

        // SystemTools 系统工具触发器，依赖 Windows 能力（全局热键/WMI/输入空闲查询），仅在 Windows 上注册。
        // 触发器 ID 沿用社区插件 SystemTools 原值，插件版用户的自动化配置可无缝迁移。
        if (System.OperatingSystem.IsWindows())
        {
            services.AddTrigger<HotkeyTrigger, HotkeyTriggerSettingsControl>();
            services.AddTrigger<UsbDeviceTrigger, UsbDeviceTriggerSettingsControl>();
            services.AddTrigger<LongIdleTrigger, LongIdleTriggerSettingsControl>();
        }
        // 规则
        services.AddRule("classisland.test.true", "总是为真", onHandle: _ => true);
        services.AddRule("classisland.test.false", "总是为假", onHandle: _ => false);
        if (!System.OperatingSystem.IsAndroid())
        {
            services.AddRule<StringMatchingSettings, RulesetStringMatchingSettingsControl>("classisland.windows.className", "前台窗口类名", "\uF4A2");
            services.AddRule<StringMatchingSettings, RulesetStringMatchingSettingsControl>("classisland.windows.text", "前台窗口标题", "\uF26B");
            services.AddRule<WindowStatusRuleSettings, WindowStatusRuleSettingsControl>("classisland.windows.status", "前台窗口状态是", "\uEC83");
            services.AddRule<StringMatchingSettings, RulesetStringMatchingSettingsControl>("classisland.windows.processName", "前台窗口进程", "\uF488");
        }
        services.AddRule<CurrentSubjectRuleSettings, CurrentSubjectRuleSettingsControl>("classisland.lessons.currentSubject", "科目是", "\uE215");
        services.AddRule<CurrentSubjectRuleSettings, CurrentSubjectRuleSettingsControl>("classisland.lessons.nextSubject", "下节课科目是", "\uE217");
        services.AddRule<CurrentSubjectRuleSettings, CurrentSubjectRuleSettingsControl>("classisland.lessons.previousSubject", "上节课科目是", "\uE226");
        services.AddRule<TimeStateRuleSettings, TimeStateRuleSettingsControl>("classisland.lessons.timeState", "当前时间状态是", "\uE4C4");
        services.AddRule<CurrentWeatherRuleSettings, CurrentWeatherRuleSettingsControl>("classisland.weather.currentWeather", "当前天气是", "\uE4DC");
        services.AddRule<CurrentWeatherRuleSettings, CurrentWeatherRuleSettingsControl>("classisland.weather.tomorrowWeather", "明天天气是", "\uE4DC");
        services.AddRule<StringMatchingSettings, RulesetStringMatchingSettingsControl>("classisland.weather.hasWeatherAlert", "存在气象预警", "\uF431");
        services.AddRule<RainTimeRuleSettings, RainTimeRuleSettingsControl>("classisland.weather.rainTime", "距离降水开始/结束还剩", "\uF43F");
        services.AddRule<SunRiseSetRuleSettings, SunRiseSetRuleSettingsControl>("classisland.weather.sunRiseSet", "是否日出/日落", "\uE150");
        // 行动提供方
        services.AddAction<SignalTriggerSettings, BroadcastSignalActionSettingsControl>("classisland.broadcastSignal", "广播信号", "\uE561");
        services.AddAction<RunAction, RunActionSettingsControl>();
        services.AddAction<NotificationAction, NotificationActionSettingsControl>();
        services.AddAction<SleepAction, SleepActionSettingsControl>();
        services.AddAction<ModifyAppSettingsAction, ModifyAppSettingsActionSettingsControl>();
        services.AddAction<WeatherNotificationAction, WeatherNotificationActionSettingControl>();
        services.AddAction<AppQuitAction>();
        services.AddAction<AppRestartAction, AppRestartActionSettingsControl>();

        // SystemTools 系统工具行动，全部依赖 Windows 能力（模拟输入/系统命令/注册表），仅在 Windows 上注册。
        // 行动 ID 沿用社区插件 SystemTools 原值，插件版用户的自动化配置可无缝迁移；启用原生版后须卸载插件版，避免 ID 重复注册。
        if (System.OperatingSystem.IsWindows())
        {
            // 模拟操作
            services.AddAction<SimulateKeyboardAction, SimulateKeyboardSettingsControl>();
            services.AddAction<SimulateKeyCombinationAction, SimulateKeyCombinationSettingsControl>();
            services.AddAction<SimulateMouseAction, SimulateMouseSettingsControl>();
            services.AddAction<TypeContentAction, TypeContentSettingsControl>();
            services.AddAction<WindowOperationAction, WindowOperationSettingsControl>();
            services.AddAction<EnterKeyAction>();
            services.AddAction<EscAction>();
            services.AddAction<AltF4Action>();
            services.AddAction<CtrlZAction>();
            services.AddAction<AltTabAction>();
            services.AddAction<F11Action>();
            // 显示设置
            services.AddAction<CloneDisplayAction, ShortcutKeyNotificationSettingsControl>();
            services.AddAction<ExtendDisplayAction, ShortcutKeyNotificationSettingsControl>();
            services.AddAction<InternalDisplayAction, ShortcutKeyNotificationSettingsControl>();
            services.AddAction<ExternalDisplayAction, ShortcutKeyNotificationSettingsControl>();
            services.AddAction<BlackScreenHtmlAction, ShortcutKeyNotificationSettingsControl>();
            services.AddAction<ShowDesktopAction, ShortcutKeyNotificationSettingsControl>();
            services.AddAction<AdjustScreenBrightnessAction, AdjustScreenBrightnessSettingsControl>();
            // 电源选项
            services.AddAction<ShutdownAction, ShutdownSettingsControl>();
            services.AddAction<AdvancedShutdownAction, AdvancedShutdownSettingsControl>();
            services.AddAction<CancelShutdownAction, ShortcutKeyNotificationSettingsControl>();
            services.AddAction<LockScreenAction, ShortcutKeyNotificationSettingsControl>();
            services.AddAction<ImmediateRestartAction>();
            services.AddAction<ImmediateShutdownAction>();
            services.AddAction<SystemSleepAction>();
            // 文件操作
            services.AddAction<CopyAction, CopySettingsControl>();
            services.AddAction<MoveAction, MoveSettingsControl>();
            services.AddAction<DeleteAction, DeleteSettingsControl>();
            // 系统个性化
            services.AddAction<ChangeWallpaperAction, WallpaperSettingsControl>();
            services.AddAction<SwitchThemeAction, ThemeSettingsControl>();
            services.AddAction<SwitchSystemAccentColorAction, AccentColorSettingsControl>();
            // 实用工具
            services.AddAction<ScreenShotAction, ScreenShotSettingsControl>();
            services.AddAction<SetVolumeAction, SetVolumeSettingsControl>();
            services.AddAction<KillProcessAction, KillProcessSettingsControl>();
            services.AddAction<EnableDeviceAction, EnableDeviceSettingsControl>();
            services.AddAction<DisableDeviceAction, DisableDeviceSettingsControl>();
            // 媒体工具
            services.AddAction<BackgroundPlayAudioAction, BackgroundPlayAudioSettingsControl>();
        }
    }

    private void RegisterAuthSpeechWeatherTemplates(IServiceCollection services)
    {
        // 认证提供方
        services.AddAuthorizeProvider<PasswordAuthorizeProvider>();
        // 语音提供方
        if (System.OperatingSystem.IsWindows()) {
            services.AddSpeechProvider<SystemSpeechService>();
        }
        services.AddSpeechProvider<EdgeTtsService, EdgeTtsSpeechServiceSettingsControl>();
        services.AddSpeechProvider<GptSoVitsService, GptSovitsSpeechServiceSettingsControl>();
        // 天气图标模板
        services.AddWeatherIconTemplate("classisland.weatherIcons.lucide", "Lucide（默认）", (this.FindResource("LucideWeatherIconTemplate") as IDataTemplate)!);
        services.AddWeatherIconTemplate("classisland.weatherIcons.fluentDesign", "Fluent Design", (this.FindResource("FluentDesignWeatherIconTemplate") as IDataTemplate)!);
        services.AddWeatherIconTemplate("classisland.weatherIcons.sfSymbols", "SF Symbols", (this.FindResource("SFSymbolsWeatherIconTemplate") as IDataTemplate)!);
        services.AddWeatherIconTemplate("classisland.weatherIcons.simpleText", "纯文本", (this.FindResource("SimpleTextWeatherIconTemplate") as IDataTemplate)!);
    }

    private void RegisterProfileTransfers(IServiceCollection services)
    {
        // 档案迁移提供方
        services.AddProfileTransferProvider<CsesImportProvider>("classisland.profileTransfer.import.cses", "从 CSES 导入", ProfileTransferProviderType.Import, "\ue6cb");
        services.AddProfileTransferProvider<ClassIsland1ImportProvider>("classisland.profileTransfer.import.legacyV1", "从 ClassIsland 1.x 导入", ProfileTransferProviderType.Import, "bitmap(avares://ClassIsland/Assets/AppLogo.png)");
        services.AddProfileTransferProvider<ClassWidgets1ImportProvider>("classisland.profileTransfer.import.classWidgets", "从 Class Widgets 1.2 导入", ProfileTransferProviderType.Import);
        services.AddProfileTransferProvider<ClassWidgets2ImportProvider>("classisland.profileTransfer.import.classWidgets2", "从 Class Widgets 2 导入", ProfileTransferProviderType.Import);
        services.AddProfileTransferProvider("classisland.profileTransfer.export.cses", "导出到 CSES", ProfileTransferProviderType.Export, CsesExportHelper.CsesExportHandler, "\ue6cb");
    }

    private void RegisterThemes(IServiceCollection services)
    {
        // Themes
        services.AddXamlTheme(new Uri("avares://ClassIsland/XamlThemes/ClassicTheme/Styles.axaml"), new ThemeManifest()
        {
            Id = "classisland.classic",
            Name = "经典",
            Description = "ClassFabric 的经典外观。",
            Banner = "avares://ClassIsland/Assets/XamlThemePreviews/ClassIsland.classic.png",
            Author = "ClassFabric",
            Url = "https://github.com/ClassIsland/ClassIsland"
        });
        services.AddXamlTheme(new Uri("avares://ClassIsland/XamlThemes/FluentTheme/Styles.axaml"), new ThemeManifest()
        {
            Id = "classisland.fluent",
            Name = "Fluent",
            Description = "焕然一新的 ClassFabric 外观。",
            Banner = "avares://ClassIsland/Assets/XamlThemePreviews/ClassIsland.fluent.png",
            Author = "ClassFabric",
            Url = "https://github.com/ClassIsland/ClassIsland",
            VerticalSafeAreaPx = 20
        });
        services.AddXamlTheme(new Uri("avares://ClassIsland/XamlThemes/RectanglesTheme/Styles.axaml"), new ThemeManifest()
        {
            Id = "classisland.rectangles",
            Name = "Rectangles",
            Description = "一次大胆的尝试",
            Banner = "avares://ClassIsland/Assets/XamlThemePreviews/ClassIsland.rectangles.png",
            Author = "ClassFabric",
            Url = "https://github.com/ClassIsland/ClassIsland",
            VerticalSafeAreaPx = 10
        });

        // 像素流动主题（原社区插件 PixelFlow @GordonYoung，MIT）。主题模板引用本程序集的
        // UltraCodeField 控件，随主工程同一次编译，不再有跨程序集 XAML 编译的依赖序问题。
        services.AddXamlTheme(new Uri("avares://ClassIsland/XamlThemes/PixelFlowTheme/Styles.axaml"), new ThemeManifest()
        {
            Id = "gordon.ultracode",
            Name = "像素流动",
            Description = "仿 Claude Code UltraCode 的像素流动动画，替换提醒的遮罩层与正文层背景。"
                          + "配色跟随应用主题色，倒计时以彩带长度表示剩余时间。",
            Author = "GordonYoung",
            Version = "1.1.0.0",
            Url = "https://github.com/Gordonynh/PixelFlow",
            Banner = "avares://ClassIsland/Assets/XamlThemePreviews/ClassIsland.fluent.png"
        }, () => new PixelFlowSettingsView());

        // 动画参数存主题自己的配置目录，注册即载入，主题内 x:Static 绑定即时生效。
        UltraCodeOptions.Initialize(Path.Combine(CommonDirectories.AppConfigPath, "Themes", "gordon.ultracode"));
        UltraCodeOptions.PaletteInvalidated += (_, _) => UltraCodePalette.Invalidate();
        UltraCodeTuning.Current = UltraCodeOptions.Current;
    }

    private void RegisterTutorialsAndEffects(IServiceCollection services)
    {
        // 教程
        if (System.OperatingSystem.IsWindows() || System.OperatingSystem.IsMacOS() || System.OperatingSystem.IsLinux())
        {
            // services.AddTutorialGroupByUri(new Uri("avares://ClassIsland/Assets/Tutorials/ClassIsland.test.json"));
            // services.AddTutorialGroupByUri(new Uri("avares://ClassIsland/Assets/Tutorials/ClassIsland.sp.json"));
            services.AddTutorialGroupByUri(ResolveLocalizedTutorialUri("classisland.getStarted"));
        }
        // 提醒效果
        services.AddNotificationEffect("classisland.ripple", "波纹", RippleEffect.Create);
        services.AddNotificationEffect("classisland.confetti", "下彩带", ConfettiEffect.Create);
        services.AddNotificationEffect("classisland.starFountain", "星星喷泉", StarFountainEffect.Create);
    }

    private void RegisterPluginsOnStartup(HostBuilderContext context, IServiceCollection services)
    {
        // Plugins
        if (!ApplicationCommand.Safe && string.IsNullOrWhiteSpace(ApplicationCommand.ImportV1) && string.IsNullOrWhiteSpace(ApplicationCommand.ImportV2))
        {
            PluginService.InitializePlugins(context, services);
        }
    }

    /// <summary>
    /// 按当前界面文化解析本地化教程资源 Uri；对应语言资源缺失时回退默认文件（简中兜底）。
    /// </summary>
    /// <param name="baseAssetName">教程资源基础名（不含扩展名，如 "classisland.getStarted"）。</param>
    private static Uri ResolveLocalizedTutorialUri(string baseAssetName)
    {
        // 注册发生在 Init 的文化设置之后，CurrentUICulture 即用户所选界面语言。
        var culture = System.Threading.Thread.CurrentThread.CurrentUICulture;
        var suffix = culture.Name switch
        {
            "zh-Hant" or "zh-TW" or "zh-HK" or "zh-MO" => "zh-Hant",
            _ when culture.TwoLetterISOLanguageName.Equals("en", StringComparison.OrdinalIgnoreCase) => "en",
            _ => null
        };
        if (suffix != null)
        {
            var localized = new Uri($"avares://ClassIsland/Assets/Tutorials/{baseAssetName}.{suffix}.json");
            if (AssetLoader.Exists(localized))
            {
                return localized;
            }
        }
        return new Uri($"avares://ClassIsland/Assets/Tutorials/{baseAssetName}.json");
    }
}
