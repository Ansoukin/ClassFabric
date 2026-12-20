using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using Avalonia;
using ClassIsland.Core;

namespace ClassIsland.Services;

internal static class LanguageService
{
    internal const string DefaultLanguageCode = "zh-Hans";

    internal static readonly IReadOnlyList<string> SupportedLanguages = ["zh-Hans", "en", "zh-Hant"];

    internal static CultureInfo ResolveCulture(string? languageCode)
    {
        // en 映射到具体区域而非中性文化，避免 CurrentUICulture 使用中性文化时的资源回退歧义。
        var cultureName = languageCode switch
        {
            "en" => "en-US",
            "zh-Hant" => "zh-Hant",
            _ => DefaultLanguageCode
        };
        try
        {
            return CultureInfo.GetCultureInfo(cultureName);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.GetCultureInfo(DefaultLanguageCode);
        }
    }

    /// <summary>
    /// 将指定语言代码应用到当前线程、进程默认文化及所有强类型 Localization 资源类的静态 Culture 属性。
    /// </summary>
    internal static CultureInfo ApplyCulture(string? languageCode)
    {
        var uiCulture = ResolveCulture(languageCode);
        Thread.CurrentThread.CurrentUICulture = uiCulture;
        CultureInfo.DefaultThreadCurrentUICulture = uiCulture;
        Thread.CurrentThread.CurrentCulture = uiCulture;
        CultureInfo.DefaultThreadCurrentCulture = uiCulture;

        // Avalonia UI 事件循环会复用启动期的 ExecutionContext，导致 AsyncLocal CurrentUICulture 在后续帧回退；
        // 显式写入所有强类型 Localization.Culture 可保证运行期切语后新实例化的页面立即生效。
        ApplyCultureToAssemblyLocalizations(typeof(LanguageService).Assembly, uiCulture);
        ApplyCultureToAssemblyLocalizations(typeof(CommonDirectories).Assembly, uiCulture);

        if (Application.Current is { } app)
        {
            app.Resources["ToggleSwitchOnContent"] = Assets.Localization.Main.Localization.ToggleSwitchOn;
            app.Resources["ToggleSwitchOffContent"] = Assets.Localization.Main.Localization.ToggleSwitchOff;
        }

        return uiCulture;
    }

    private static void ApplyCultureToAssemblyLocalizations(Assembly assembly, CultureInfo culture)
    {
        foreach (var type in assembly.GetTypes())
        {
            if (!string.Equals(type.Name, "Localization", StringComparison.Ordinal))
            {
                continue;
            }

            var cultureProp = type.GetProperty("Culture", BindingFlags.Public | BindingFlags.Static);
            if (cultureProp is { CanWrite: true } && cultureProp.PropertyType == typeof(CultureInfo))
            {
                cultureProp.SetValue(null, culture);
            }
        }
    }

    internal static string ReadLanguageCodeFromSettingsFile()
    {
        try
        {
            var path = Path.Combine(CommonDirectories.AppRootFolderPath, "Settings.json");
            if (!File.Exists(path))
            {
                return DefaultLanguageCode;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty("LanguageCode", out var property) ||
                property.ValueKind != JsonValueKind.String)
            {
                return DefaultLanguageCode;
            }

            return property.GetString() ?? DefaultLanguageCode;
        }
        catch (Exception)
        {
            // 启动极早期调用，日志系统未必就绪；任何异常一律回退默认语言。
            return DefaultLanguageCode;
        }
    }
}
