using System.Globalization;
using System.Reflection;
using Avalonia.Media;

namespace ClassIsland.Suite.Ui;

/// <summary>
/// 套件共享 UI 视觉资源与多语言运行期切换工具。
/// </summary>
public static class SuiteUiResources
{
    public const string DefaultLanguageCode = "zh-Hans";

    public static FontFamily FluentIconsFontFamily { get; } =
        new("avares://ClassIsland.Suite.Ui/Assets/Fonts/#FluentSystemIcons-Resizable");

    public static CultureInfo ResolveCulture(string? languageCode)
    {
        var normalized = NormalizeLanguageCode(languageCode);
        var cultureName = string.Equals(normalized, "en", StringComparison.OrdinalIgnoreCase)
            ? "en-US"
            : normalized;

        try
        {
            return CultureInfo.GetCultureInfo(cultureName);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.GetCultureInfo(DefaultLanguageCode);
        }
    }

    public static string NormalizeLanguageCode(string? languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode))
        {
            return DefaultLanguageCode;
        }

        var trimmed = languageCode.Trim();
        if (trimmed.Equals("en", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("en-US", StringComparison.OrdinalIgnoreCase))
        {
            return "en";
        }

        if (trimmed.Equals("zh-Hant", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("zh-TW", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("zh-HK", StringComparison.OrdinalIgnoreCase))
        {
            return "zh-Hant";
        }

        if (trimmed.Equals("zh-Hans", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("zh-CN", StringComparison.OrdinalIgnoreCase))
        {
            return DefaultLanguageCode;
        }

        // 对未来扩展的任意合法 BCP-47 语言代码原样保留，仅非法值回退默认语言。
        try
        {
            _ = CultureInfo.GetCultureInfo(trimmed);
            return trimmed;
        }
        catch (CultureNotFoundException)
        {
            return DefaultLanguageCode;
        }
    }

    /// <summary>
    /// 将指定语言代码应用到当前线程、进程默认文化及目标程序集中所有强类型 <c>Localization</c> 类。
    /// </summary>
    public static CultureInfo ApplyCulture(string? languageCode, params Assembly[] assemblies)
    {
        var culture = ResolveCulture(languageCode);
        Thread.CurrentThread.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        Thread.CurrentThread.CurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;

        foreach (var assembly in assemblies)
        {
            ApplyCultureToAssemblyLocalizations(assembly, culture);
        }

        return culture;
    }

    public static string ResolveLocalizedText(
        IReadOnlyDictionary<string, string>? localized,
        string? languageCode,
        string fallback = "")
    {
        if (localized is null || localized.Count == 0)
        {
            return fallback;
        }

        var normalized = NormalizeLanguageCode(languageCode);
        if (localized.TryGetValue(normalized, out var direct) && !string.IsNullOrWhiteSpace(direct))
        {
            return direct;
        }

        if (localized.TryGetValue(DefaultLanguageCode, out var zhHans) && !string.IsNullOrWhiteSpace(zhHans))
        {
            return zhHans;
        }

        if (localized.TryGetValue("en", out var en) && !string.IsNullOrWhiteSpace(en))
        {
            return en;
        }

        foreach (var value in localized.Values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return fallback;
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
}
