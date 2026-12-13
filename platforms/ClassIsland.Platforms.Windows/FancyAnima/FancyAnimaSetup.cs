using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Shared.Helpers;
using FancyAnima.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FancyAnima;

/// <summary>
/// 涟漪特效（原社区插件 FancyAnima @Tiny-Nick，MIT）的原生装配。
/// 提醒播放时在主窗口所在显示器播放一圈涟漪扩散动画。
/// </summary>
/// <remarks>
/// 原社区插件版已并入平台工程：文件位置与命名空间不变，注册入口从插件管线改为
/// Program.ConfigurePlatformServices 的 Windows 段。配置入口在「主界面-窗口」设置页
/// （经 IFancyAnimaSettings 契约），不注册原插件的独立设置页；触发完全归提醒管线，
/// 特效风格选为涟漪时 NotificationWorkerService 经 INotificationRippleEffect 播放。
/// </remarks>
public static class FancyAnimaSetup
{
    /// <summary>涟漪特效设置统一存 Config/Features/ 下，与社区插件版配置互不干扰。</summary>
    private static readonly string ConfigFolderPath =
        Path.Combine(CommonDirectories.AppConfigPath, "Features", "FancyAnima");

    public static void Register(IServiceCollection services)
    {
        Directory.CreateDirectory(ConfigFolderPath);
        var settings = ConfigureFileHelper.LoadConfig<Settings.Settings>(Path.Combine(ConfigFolderPath, "Settings.json"));
        settings.PropertyChanged += (_, _) =>
        {
            ConfigureFileHelper.SaveConfig(Path.Combine(ConfigFolderPath, "Settings.json"), settings);
        };
        services.AddSingleton(settings);
        services.AddSingleton<IFancyAnimaSettings>(settings);

        services.AddSingleton<FancyAnimaHost>(sp => new FancyAnimaHost(
            sp.GetRequiredService<Settings.Settings>(),
            sp.GetRequiredService<ILogger<FancyAnimaHost>>(),
            // 主题主色兜底：随取随读应用设置里的强调色，播放时才是准确值。
            () => ClassIsland.Shared.IAppHost.GetService<ClassIsland.Services.SettingsService>().Settings.PrimaryColor));
        services.AddHostedService(sp => sp.GetRequiredService<FancyAnimaHost>());
        // 提醒管线经此入口按特效风格触发涟漪
        services.AddSingleton<INotificationRippleEffect>(sp => sp.GetRequiredService<FancyAnimaHost>());
    }
}
