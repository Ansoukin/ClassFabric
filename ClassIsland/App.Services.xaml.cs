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
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Enums.Profile;
using ClassIsland.Core.Extensions.Registry;
using ClassIsland.Core.Helpers;
using ClassIsland.Core.Models.Automation;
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
using ClassIsland.Services.WebDav;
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
        services.AddSingleton<WebDavCredentialStore>();
        services.AddSingleton<WebDavClient>();
        services.AddSingleton<WebDavBackupService>();
        services.AddHostedService(provider => provider.GetRequiredService<WebDavBackupService>());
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
        services.AddSingleton<ClassIsland.Services.Suite.SuiteBusHostService>();
        services.AddSingleton<ClassIsland.Services.Suite.ISuiteBusHostService>(provider =>
            provider.GetRequiredService<ClassIsland.Services.Suite.SuiteBusHostService>());
        services.AddHostedService(provider =>
            provider.GetRequiredService<ClassIsland.Services.Suite.SuiteBusHostService>());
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
        services.AddTransient<ClassIsland.ViewModels.DevPortal.FabricBusDiagnosticViewModel>();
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
        services.AddTransient<ExtensionAppsSettingsViewModel>();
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
        LocalizeRegisteredMainViewPages(services);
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
        if (!System.OperatingSystem.IsAndroid())
        {
            services.AddSettingsPage<ExtensionAppsSettingsPage>();
        }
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
        LocalizeRegisteredComponents();
        // 提醒提供方
        services.AddNotificationProvider<ClassNotificationProvider, ClassNotificationProviderSettingsControl>();
        services.AddNotificationProvider<AfterSchoolNotificationProvider, AfterSchoolNotificationProviderSettingsControl>();
        services.AddNotificationProvider<WeatherNotificationProvider, WeatherNotificationProviderSettingsControl>();
        services.AddNotificationProvider<ManagementNotificationProvider>();
        services.AddNotificationProvider<ActionNotificationProvider>();
        services.AddNotificationProvider<SystemToolsNotificationProvider>();
        services.AddNotificationProvider<SuiteNotificationProvider>();
        LocalizeRegisteredNotificationProviders();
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
        LocalizeRegisteredAttachedSettings();
    }

    private static void LocalizeRegisteredComponents()
    {
        foreach (var info in ComponentRegistryService.Registered)
        {
            var localized = info.Guid.ToString().ToUpperInvariant() switch
            {
                "9E1AF71D-8F77-4B21-A342-448787104DD9" => (
                    Assets.Localization.Controls.Components.Localization.ComponentName_ClockComponent,
                    Assets.Localization.Controls.Components.Localization.ComponentDesc_ClockComponent),
                "7C645D35-8151-48BA-B4AC-15017460D994" => (
                    Assets.Localization.Controls.Components.Localization.ComponentName_CountDownComponent,
                    Assets.Localization.Controls.Components.Localization.ComponentDesc_CountDownComponent),
                "DF3F8295-21F6-482E-BADA-FA0E5F14BB66" => (
                    Assets.Localization.Controls.Components.Localization.ComponentName_DateComponent,
                    Assets.Localization.Controls.Components.Localization.ComponentDesc_DateComponent),
                "C911D762-107F-40C6-84CC-0146AB3C86B1" => (
                    Assets.Localization.Controls.Components.Localization.ComponentName_GroupComponent,
                    Assets.Localization.Controls.Components.Localization.ComponentDesc_GroupComponent),
                "70FCD5EA-3FAE-4E06-ACA2-4F4DF47F9ACD" => (
                    Assets.Localization.Controls.Components.Localization.ComponentName_RollingComponent,
                    Assets.Localization.Controls.Components.Localization.ComponentDesc_RollingComponent),
                "1DB2017D-E374-4BC6-9D57-0B4ADF03A6B8" => (
                    Assets.Localization.Controls.Components.Localization.ComponentName_ScheduleComponent,
                    Assets.Localization.Controls.Components.Localization.ComponentDesc_ScheduleComponent),
                "AB0F26D5-9DF6-4575-B844-73B04D0907C1" => (
                    Assets.Localization.Controls.Components.Localization.ComponentName_SeparatorComponent,
                    Assets.Localization.Controls.Components.Localization.ComponentDesc_SeparatorComponent),
                "7E19A113-D281-4F33-970A-834A0B78B5AD" => (
                    Assets.Localization.Controls.Components.Localization.ComponentName_SlideComponent,
                    Assets.Localization.Controls.Components.Localization.ComponentDesc_SlideComponent),
                "2D849ECE-9F21-4C78-9434-415CFC283294" => (
                    Assets.Localization.Controls.Components.Localization.ComponentName_StackComponent,
                    Assets.Localization.Controls.Components.Localization.ComponentDesc_StackComponent),
                "EE8F66BD-C423-4E7C-AB46-AA9976B00E08" => (
                    Assets.Localization.Controls.Components.Localization.ComponentName_TextComponent,
                    Assets.Localization.Controls.Components.Localization.ComponentDesc_TextComponent),
                "CA495086-E297-4BEB-9603-C5C1C1A8551E" => (
                    Assets.Localization.Controls.Components.Localization.ComponentName_WeatherComponent,
                    Assets.Localization.Controls.Components.Localization.ComponentDesc_WeatherComponent),
                _ => ((string?)null, (string?)null)
            };
            if (!string.IsNullOrEmpty(localized.Item1))
            {
                info.Name = localized.Item1;
            }
            if (!string.IsNullOrEmpty(localized.Item2))
            {
                info.Description = localized.Item2;
            }
        }
    }

    private static void LocalizeRegisteredAttachedSettings()
    {
        foreach (var info in IAttachedSettingsHostService.RegisteredControls)
        {
            var localized = info.Guid.ToString().ToUpperInvariant() switch
            {
                "8FBC3A26-6D20-44DD-B895-B9411E3DDC51" => Assets.Localization.Controls.AttachedSettings.Localization.ControlNameAfterSchoolNotification,
                "08F0D9C3-C770-4093-A3D0-02F3D90C24BC" => Assets.Localization.Controls.AttachedSettings.Localization.ControlNameClassNotification,
                "58E5B69A-764A-472B-BCF7-003B6A8C7FDF" => Assets.Localization.Controls.AttachedSettings.Localization.ControlNameLessonControl,
                "4B7774CC-4169-463B-8C87-39A7641B90B5" => Assets.Localization.Controls.AttachedSettings.Localization.ControlNameRealtimeNotification,
                "7625DE96-38AA-4B71-B478-3F156DD9458D" => Assets.Localization.Controls.AttachedSettings.Localization.ControlNameWeatherNotification,
                _ => null
            };
            if (!string.IsNullOrEmpty(localized))
            {
                info.Name = localized;
            }
        }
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
        if (!System.OperatingSystem.IsAndroid())
        {
            services.AddTrigger<SuiteEventTrigger, SuiteEventTriggerSettingsControl>();
        }

        // SystemTools 系统工具触发器，依赖 Windows 能力（全局热键/WMI/输入空闲查询），仅在 Windows 上注册。
        // 触发器 ID 沿用社区插件 SystemTools 原值，插件版用户的自动化配置可无缝迁移。
        if (System.OperatingSystem.IsWindows())
        {
            services.AddTrigger<HotkeyTrigger, HotkeyTriggerSettingsControl>();
            services.AddTrigger<UsbDeviceTrigger, UsbDeviceTriggerSettingsControl>();
            services.AddTrigger<LongIdleTrigger, LongIdleTriggerSettingsControl>();
        }
        // 规则
        services.AddRule("classisland.test.true", Assets.Localization.Services.Automation.Localization.RuleAlwaysTrue, onHandle: _ => true);
        services.AddRule("classisland.test.false", Assets.Localization.Services.Automation.Localization.RuleAlwaysFalse, onHandle: _ => false);
        if (!System.OperatingSystem.IsAndroid())
        {
            services.AddRule<StringMatchingSettings, RulesetStringMatchingSettingsControl>("classisland.windows.className", Assets.Localization.Services.Automation.Localization.RuleWindowClassName, "\uF4A2");
            services.AddRule<StringMatchingSettings, RulesetStringMatchingSettingsControl>("classisland.windows.text", Assets.Localization.Services.Automation.Localization.RuleWindowTitle, "\uF26B");
            services.AddRule<WindowStatusRuleSettings, WindowStatusRuleSettingsControl>("classisland.windows.status", Assets.Localization.Services.Automation.Localization.RuleWindowStatus, "\uEC83");
            services.AddRule<StringMatchingSettings, RulesetStringMatchingSettingsControl>("classisland.windows.processName", Assets.Localization.Services.Automation.Localization.RuleWindowProcess, "\uF488");
            services.AddRule<SuiteStateRuleSettings, SuiteStateRuleSettingsControl>("classisland.suite.state", "拓展应用处于指定状态", ClassIsland.Core.Icons.FluentIcons.PlugConnectedRegular);
        }
        services.AddRule<CurrentSubjectRuleSettings, CurrentSubjectRuleSettingsControl>("classisland.lessons.currentSubject", Assets.Localization.Services.Automation.Localization.RuleCurrentSubject, "\uE215");
        services.AddRule<CurrentSubjectRuleSettings, CurrentSubjectRuleSettingsControl>("classisland.lessons.nextSubject", Assets.Localization.Services.Automation.Localization.RuleNextSubject, "\uE217");
        services.AddRule<CurrentSubjectRuleSettings, CurrentSubjectRuleSettingsControl>("classisland.lessons.previousSubject", Assets.Localization.Services.Automation.Localization.RulePreviousSubject, "\uE226");
        services.AddRule<TimeStateRuleSettings, TimeStateRuleSettingsControl>("classisland.lessons.timeState", Assets.Localization.Services.Automation.Localization.RuleTimeState, "\uE4C4");
        services.AddRule<CurrentWeatherRuleSettings, CurrentWeatherRuleSettingsControl>("classisland.weather.currentWeather", Assets.Localization.Services.Automation.Localization.RuleCurrentWeather, "\uE4DC");
        services.AddRule<CurrentWeatherRuleSettings, CurrentWeatherRuleSettingsControl>("classisland.weather.tomorrowWeather", Assets.Localization.Services.Automation.Localization.RuleTomorrowWeather, "\uE4DC");
        services.AddRule<StringMatchingSettings, RulesetStringMatchingSettingsControl>("classisland.weather.hasWeatherAlert", Assets.Localization.Services.Automation.Localization.RuleHasWeatherAlert, "\uF431");
        services.AddRule<RainTimeRuleSettings, RainTimeRuleSettingsControl>("classisland.weather.rainTime", Assets.Localization.Services.Automation.Localization.RuleRainTime, "\uF43F");
        services.AddRule<SunRiseSetRuleSettings, SunRiseSetRuleSettingsControl>("classisland.weather.sunRiseSet", Assets.Localization.Services.Automation.Localization.RuleSunRiseSet, "\uE150");
        // 行动提供方
        services.AddAction<SignalTriggerSettings, BroadcastSignalActionSettingsControl>("classisland.broadcastSignal", Assets.Localization.Services.Automation.Localization.ActionBroadcastSignal, "\uE561");
        services.AddAction<RunAction, RunActionSettingsControl>();
        services.AddAction<NotificationAction, NotificationActionSettingsControl>();
        services.AddAction<SleepAction, SleepActionSettingsControl>();
        services.AddAction<ModifyAppSettingsAction, ModifyAppSettingsActionSettingsControl>();
        services.AddAction<WeatherNotificationAction, WeatherNotificationActionSettingControl>();
        services.AddAction<AppQuitAction>();
        services.AddAction<AppRestartAction, AppRestartActionSettingsControl>();
        if (!System.OperatingSystem.IsAndroid())
        {
            services.AddAction<SuiteInvokeAction, SuiteInvokeActionSettingsControl>();
        }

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

        LocalizeRegisteredAutomationItems();
    }

    private static void LocalizeRegisteredAutomationItems()
    {
        foreach (var trigger in IAutomationService.RegisteredTriggers)
        {
            var localized = trigger.Id switch
            {
                "classisland.lifetime.startup" => Assets.Localization.Services.Automation.Localization.TriggerAppStartup,
                "classisland.lifetime.stopping" => Assets.Localization.Services.Automation.Localization.TriggerAppStopping,
                "classisland.cron" => Assets.Localization.Services.Automation.Localization.TriggerCron,
                "classisland.lessons.currentTimeStateChanged" => Assets.Localization.Services.Automation.Localization.TriggerCurrentTimeStateChanged,
                "SystemTools.HotkeyTrigger" => Assets.Localization.Services.Automation.Localization.TriggerHotkey,
                "SystemTools.LongIdleTrigger" => Assets.Localization.Services.Automation.Localization.TriggerLongIdle,
                "classisland.lessons.onAfterSchool" => Assets.Localization.Services.Automation.Localization.TriggerOnAfterSchool,
                "classisland.lessons.onBreakingTime" => Assets.Localization.Services.Automation.Localization.TriggerOnBreakingTime,
                "classisland.lessons.onClass" => Assets.Localization.Services.Automation.Localization.TriggerOnClass,
                "classisland.lessons.preTimePoint" => Assets.Localization.Services.Automation.Localization.TriggerPreTimePoint,
                "classisland.ruleSet.rulesetChanged" => Assets.Localization.Services.Automation.Localization.TriggerRulesetChanged,
                "classisland.signal" => Assets.Localization.Services.Automation.Localization.TriggerSignal,
                "classisland.trayMenu" => Assets.Localization.Services.Automation.Localization.TriggerTrayMenu,
                "classisland.uri" => Assets.Localization.Services.Automation.Localization.TriggerUri,
                "SystemTools.UsbDeviceTrigger" => Assets.Localization.Services.Automation.Localization.TriggerUsbDevice,
                _ => null
            };
            if (!string.IsNullOrEmpty(localized))
            {
                trigger.Name = localized;
            }
        }

        foreach (var (id, info) in IActionService.ActionInfos)
        {
            var localized = GetLocalizedActionName(id);
            if (!string.IsNullOrEmpty(localized))
            {
                info.Name = localized;
            }
        }

        for (var i = 0; i < IActionService.ActionMenuTree.Count; i++)
        {
            if (IActionService.ActionMenuTree[i] is not ActionMenuTreeItem menuItem)
            {
                continue;
            }

            var localized = GetLocalizedActionName(menuItem.ActionItemId);
            if (!string.IsNullOrEmpty(localized) && !string.Equals(menuItem.Name, localized, StringComparison.Ordinal))
            {
                // ActionMenuTree 是按 Name 索引的 KeyedCollection，改名前后需移除再插回以重建键索引。
                IActionService.ActionMenuTree.RemoveAt(i);
                menuItem.Name = localized;
                IActionService.ActionMenuTree.Insert(i, menuItem);
            }
        }
    }

    private static string? GetLocalizedActionName(string id) => id switch
    {
        "classisland.broadcastSignal" => Assets.Localization.Services.Automation.Localization.ActionBroadcastSignal,
        "classisland.action.sleep" => Assets.Localization.Services.Automation.Localization.ActionSleep,
        "classisland.app.quit" => Assets.Localization.Services.Automation.Localization.ActionAppQuit,
        "classisland.app.restart" => Assets.Localization.Services.Automation.Localization.ActionAppRestart,
        "classisland.settings" => Assets.Localization.Services.Automation.Localization.GroupAppSettings,
        "classisland.showNotification" => Assets.Localization.Services.Automation.Localization.ActionShowNotification,
        "classisland.os.run" => Assets.Localization.Services.Automation.Localization.GroupRun,
        "classisland.notification.weather" => Assets.Localization.Services.Automation.Localization.ActionWeatherNotification,
        "SystemTools.AdjustScreenBrightness" => Assets.Localization.Services.Automation.Localization.ActionAdjustBrightness,
        "SystemTools.AdvancedShutdown" => Assets.Localization.Services.Automation.Localization.ActionAdvancedShutdown,
        "SystemTools.AltF4" => Assets.Localization.Services.Automation.Localization.ActionKeyAltF4,
        "SystemTools.AltTab" => Assets.Localization.Services.Automation.Localization.ActionKeyAltTab,
        "SystemTools.BackgroundPlayAudio" => Assets.Localization.Services.Automation.Localization.ActionBackgroundPlayAudio,
        "SystemTools.BlackScreenHtml" => Assets.Localization.Services.Automation.Localization.ActionBlackScreenHtml,
        "SystemTools.CancelShutdown" => Assets.Localization.Services.Automation.Localization.ActionCancelShutdown,
        "SystemTools.ChangeWallpaper" => Assets.Localization.Services.Automation.Localization.ActionChangeWallpaper,
        "SystemTools.CloneDisplay" => Assets.Localization.Services.Automation.Localization.ActionCloneDisplay,
        "SystemTools.Copy" => Assets.Localization.Services.Automation.Localization.ActionCopy,
        "SystemTools.CtrlZ" => Assets.Localization.Services.Automation.Localization.ActionKeyCtrlZ,
        "SystemTools.Delete" => Assets.Localization.Services.Automation.Localization.ActionDelete,
        "SystemTools.DisableDevice" => Assets.Localization.Services.Automation.Localization.ActionDisableDevice,
        "SystemTools.EnableDevice" => Assets.Localization.Services.Automation.Localization.ActionEnableDevice,
        "SystemTools.EnterKey" => Assets.Localization.Services.Automation.Localization.ActionKeyEnter,
        "SystemTools.EscKey" => Assets.Localization.Services.Automation.Localization.ActionKeyEsc,
        "SystemTools.ExtendDisplay" => Assets.Localization.Services.Automation.Localization.ActionExtendDisplay,
        "SystemTools.ExternalDisplay" => Assets.Localization.Services.Automation.Localization.ActionExternalDisplay,
        "SystemTools.F11Key" => Assets.Localization.Services.Automation.Localization.ActionKeyF11,
        "SystemTools.ImmediateRestart" => Assets.Localization.Services.Automation.Localization.ActionImmediateRestart,
        "SystemTools.ImmediateShutdown" => Assets.Localization.Services.Automation.Localization.ActionImmediateShutdown,
        "SystemTools.InternalDisplay" => Assets.Localization.Services.Automation.Localization.ActionInternalDisplay,
        "SystemTools.KillProcess" => Assets.Localization.Services.Automation.Localization.ActionKillProcess,
        "SystemTools.LockScreen" => Assets.Localization.Services.Automation.Localization.ActionLockScreen,
        "SystemTools.Move" => Assets.Localization.Services.Automation.Localization.ActionMove,
        "SystemTools.ScreenShot" => Assets.Localization.Services.Automation.Localization.ActionScreenShot,
        "SystemTools.SetVolume" => Assets.Localization.Services.Automation.Localization.ActionSetVolume,
        "SystemTools.ShowDesktop" => Assets.Localization.Services.Automation.Localization.ActionShowDesktop,
        "SystemTools.Shutdown" => Assets.Localization.Services.Automation.Localization.ActionShutdown,
        "SystemTools.SimulateKeyboard" => Assets.Localization.Services.Automation.Localization.ActionSimulateKeyboard,
        "SystemTools.SimulateKeyCombination" => Assets.Localization.Services.Automation.Localization.ActionSimulateKeyCombo,
        "SystemTools.SimulateMouse" => Assets.Localization.Services.Automation.Localization.ActionSimulateMouse,
        "SystemTools.SwitchSystemAccentColor" => Assets.Localization.Services.Automation.Localization.ActionSwitchAccentColor,
        "SystemTools.SwitchTheme" => Assets.Localization.Services.Automation.Localization.ActionSwitchTheme,
        "SystemTools.Sleep" => Assets.Localization.Services.Automation.Localization.ActionSystemSleep,
        "SystemTools.TypeContent" => Assets.Localization.Services.Automation.Localization.ActionTypeContent,
        "SystemTools.WindowOperation" => Assets.Localization.Services.Automation.Localization.ActionWindowOperation,
        _ => null
    };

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
        LocalizeRegisteredSpeechAndAuthProviders();
        // 天气图标模板
        services.AddWeatherIconTemplate("classisland.weatherIcons.lucide", Assets.Localization.Services.App.Localization.WeatherIconTemplateLucideDefault, (this.FindResource("LucideWeatherIconTemplate") as IDataTemplate)!);
        services.AddWeatherIconTemplate("classisland.weatherIcons.fluentDesign", "Fluent Design", (this.FindResource("FluentDesignWeatherIconTemplate") as IDataTemplate)!);
        services.AddWeatherIconTemplate("classisland.weatherIcons.sfSymbols", "SF Symbols", (this.FindResource("SFSymbolsWeatherIconTemplate") as IDataTemplate)!);
        services.AddWeatherIconTemplate("classisland.weatherIcons.simpleText", Assets.Localization.Services.App.Localization.WeatherIconTemplateSimpleText, (this.FindResource("SimpleTextWeatherIconTemplate") as IDataTemplate)!);
    }

    private void RegisterProfileTransfers(IServiceCollection services)
    {
        // 档案迁移提供方
        services.AddProfileTransferProvider<CsesImportProvider>("classisland.profileTransfer.import.cses", Assets.Localization.Services.ProfileTransfer.Localization.ProviderImportCses, ProfileTransferProviderType.Import, "\ue6cb");
        services.AddProfileTransferProvider<ClassIsland1ImportProvider>("classisland.profileTransfer.import.legacyV1", Assets.Localization.Services.ProfileTransfer.Localization.ProviderImportLegacyV1, ProfileTransferProviderType.Import, "bitmap(avares://ClassIsland/Assets/AppLogo.png)");
        services.AddProfileTransferProvider<ClassWidgets1ImportProvider>("classisland.profileTransfer.import.classWidgets", Assets.Localization.Services.ProfileTransfer.Localization.ProviderImportClassWidgets1, ProfileTransferProviderType.Import);
        services.AddProfileTransferProvider<ClassWidgets2ImportProvider>("classisland.profileTransfer.import.classWidgets2", Assets.Localization.Services.ProfileTransfer.Localization.ProviderImportClassWidgets2, ProfileTransferProviderType.Import);
        services.AddProfileTransferProvider("classisland.profileTransfer.export.cses", Assets.Localization.Services.ProfileTransfer.Localization.ProviderExportCses, ProfileTransferProviderType.Export, CsesExportHelper.CsesExportHandler, "\ue6cb");
    }

    private void RegisterThemes(IServiceCollection services)
    {
        // Themes
        services.AddXamlTheme(new Uri("avares://ClassIsland/XamlThemes/ClassicTheme/Styles.axaml"), new ThemeManifest()
        {
            Id = "classisland.classic",
            Name = Assets.Localization.Services.App.Localization.ThemeClassicName,
            Description = Assets.Localization.Services.App.Localization.ThemeClassicDesc,
            Banner = "avares://ClassIsland/Assets/XamlThemePreviews/ClassIsland.classic.png",
            Author = "ClassFabric",
            Url = "https://github.com/ClassIsland/ClassIsland"
        });
        services.AddXamlTheme(new Uri("avares://ClassIsland/XamlThemes/FluentTheme/Styles.axaml"), new ThemeManifest()
        {
            Id = "classisland.fluent",
            Name = "Fluent",
            Description = Assets.Localization.Services.App.Localization.ThemeFluentDesc,
            Banner = "avares://ClassIsland/Assets/XamlThemePreviews/ClassIsland.fluent.png",
            Author = "ClassFabric",
            Url = "https://github.com/ClassIsland/ClassIsland",
            VerticalSafeAreaPx = 20
        });
        services.AddXamlTheme(new Uri("avares://ClassIsland/XamlThemes/RectanglesTheme/Styles.axaml"), new ThemeManifest()
        {
            Id = "classisland.rectangles",
            Name = "Rectangles",
            Description = Assets.Localization.Services.App.Localization.ThemeRectanglesDesc,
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
            Name = Assets.Localization.Services.App.Localization.ThemePixelFlowName,
            Description = Assets.Localization.Services.App.Localization.ThemePixelFlowDesc,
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
        services.AddNotificationEffect("classisland.ripple", Assets.Localization.Services.App.Localization.NotificationEffectRipple, RippleEffect.Create);
        services.AddNotificationEffect("classisland.confetti", Assets.Localization.Services.App.Localization.NotificationEffectConfetti, ConfettiEffect.Create);
        services.AddNotificationEffect("classisland.starFountain", Assets.Localization.Services.App.Localization.NotificationEffectStarFountain, StarFountainEffect.Create);
    }

    private static void LocalizeRegisteredMainViewPages(IServiceCollection services)
    {
        foreach (var descriptor in services)
        {
            if (descriptor.ServiceType != typeof(MainViewPageInfo) ||
                descriptor.ImplementationInstance is not MainViewPageInfo info)
            {
                continue;
            }

            var localized = info.Id switch
            {
                "classisland.today" => Assets.Localization.Views.MainView.Localization.MainViewPageToday,
                "classisland.week" => Assets.Localization.Views.MainView.Localization.MainViewPageWeek,
                "classisland.more" => Assets.Localization.Views.MainView.Localization.MainViewPageMore,
                _ => null
            };
            if (!string.IsNullOrEmpty(localized))
            {
                info.Name = localized;
            }
        }
    }

    private static void LocalizeRegisteredNotificationProviders()
    {
        foreach (var provider in NotificationProviderRegistryService.RegisteredProviders)
        {
            var (name, desc) = provider.Guid.ToString().ToUpperInvariant() switch
            {
                "08F0D9C3-C770-4093-A3D0-02F3D90C24BC" => (
                    Assets.Localization.Services.App.Localization.NotifProviderClassName,
                    Assets.Localization.Services.App.Localization.NotifProviderClassDesc),
                "8FBC3A26-6D20-44DD-B895-B9411E3DDC51" => (
                    Assets.Localization.Services.App.Localization.NotifProviderAfterSchoolName,
                    Assets.Localization.Services.App.Localization.NotifProviderAfterSchoolDesc),
                "7625DE96-38AA-4B71-B478-3F156DD9458D" => (
                    Assets.Localization.Services.App.Localization.NotifProviderWeatherName,
                    Assets.Localization.Services.App.Localization.NotifProviderWeatherDesc),
                "0117FB4F-5374-434A-97FB-4F5374634A07" => (
                    Assets.Localization.Services.App.Localization.NotifProviderManagementName,
                    Assets.Localization.Services.App.Localization.NotifProviderManagementDesc),
                "4B12F124-8585-43C7-AFC5-7BBB7CBE60D6" => (
                    Assets.Localization.Services.App.Localization.NotifProviderActionName,
                    Assets.Localization.Services.App.Localization.NotifProviderActionDesc),
                "7E9A3D5C-1B8F-4E2A-9C6D-0F5E8B1A4D7C" => (
                    Assets.Localization.Services.App.Localization.NotifProviderSystemToolsName,
                    Assets.Localization.Services.App.Localization.NotifProviderSystemToolsDesc),
                "2C7F4D81-6A9B-4F0E-8B12-9A5E3C1D7F40" => (
                    Assets.Localization.Services.App.Localization.NotifProviderSuiteName,
                    Assets.Localization.Services.App.Localization.NotifProviderSuiteDesc),
                _ => ((string?)null, (string?)null)
            };
            if (!string.IsNullOrEmpty(name)) provider.Name = name;
            if (!string.IsNullOrEmpty(desc)) provider.Description = desc;

            foreach (var ch in provider.RegisteredChannels)
            {
                var (chName, chDesc) = ch.Guid.ToString().ToUpperInvariant() switch
                {
                    "CDDFE7FF-B904-4C73-B458-82793B2F66E9" => (
                        Assets.Localization.Services.App.Localization.NotifChannelPrepareOnClassName,
                        Assets.Localization.Services.App.Localization.NotifChannelPrepareOnClassDesc),
                    "AFF5B9A4-037C-4A71-8563-C9EA87DDA75C" => (
                        Assets.Localization.Services.App.Localization.NotifChannelOnClassName,
                        Assets.Localization.Services.App.Localization.NotifChannelOnClassDesc),
                    "77C9F3FB-0A2A-4B22-BDDF-3C333462B2F9" => (
                        Assets.Localization.Services.App.Localization.NotifChannelOnBreakingName,
                        Assets.Localization.Services.App.Localization.NotifChannelOnBreakingDesc),
                    "6F8C2B4A-9D1E-5F3B-8A7C-1E4D9F6B3A8C" => (
                        (string?)null,
                        Assets.Localization.Services.App.Localization.NotifChannelSystemToolsDesc),
                    "A8E31C54-9D2B-47A1-B6E0-4F2C8D1A3B9E" => (
                        Assets.Localization.Services.App.Localization.NotifChannelSuiteName,
                        Assets.Localization.Services.App.Localization.NotifChannelSuiteDesc),
                    _ => ((string?)null, (string?)null)
                };
                if (!string.IsNullOrEmpty(chName)) ch.Name = chName;
                if (!string.IsNullOrEmpty(chDesc)) ch.Description = chDesc;
            }
        }
    }

    private static void LocalizeRegisteredSpeechAndAuthProviders()
    {
        foreach (var speech in SpeechProviderRegistryService.RegisteredProviders)
        {
            if (speech.Id == "classisland.speech.system")
            {
                speech.Name = Assets.Localization.Services.App.Localization.SpeechProviderSystemTtsName;
            }
        }

        foreach (var auth in AuthorizeProviderRegistryService.RegisteredAuthorizeProviders)
        {
            if (auth.Id == "classisland.authProviders.password")
            {
                auth.Name = Assets.Localization.Services.App.Localization.AuthProviderPasswordName;
            }
        }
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
