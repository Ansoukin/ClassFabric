using System;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using ClassIsland.Assets.Localization.Windows.Welcome;
using ClassIsland.Services;
using ClassIsland.ViewModels;

namespace ClassIsland.Views.WelcomePages;

public partial class LanguagePage : UserControl, IWelcomePage
{
    public WelcomeViewModel ViewModel { get; set; } = null!;

    private string _selectedCode = LanguageService.DefaultLanguageCode;
    private string _systemRecommendedCode = "zh-Hans";

    public LanguagePage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        _systemRecommendedCode = DetectSystemLanguageCode();
        RecZhHans.IsVisible = _systemRecommendedCode == "zh-Hans";
        RecZhHant.IsVisible = _systemRecommendedCode == "zh-Hant";
        RecEn.IsVisible = _systemRecommendedCode == "en";

        var currentCode = ViewModel?.SettingsService.Settings.LanguageCode ?? LanguageService.DefaultLanguageCode;
        _selectedCode = NormalizeCode(currentCode);
        UpdateSelectionVisuals(_selectedCode);
        PreviewStage(_selectedCode, animate: false);
        RefreshLocalizedText();
    }

    private static string DetectSystemLanguageCode()
    {
        var name = CultureInfo.InstalledUICulture.Name.ToLowerInvariant();
        if (name.StartsWith("zh"))
        {
            return name.Contains("hant") || name.Contains("tw") || name.Contains("hk") || name.Contains("mo")
                ? "zh-Hant"
                : "zh-Hans";
        }

        return "en";
    }

    private static string NormalizeCode(string? code)
    {
        if (string.Equals(code, "zh-Hant", StringComparison.OrdinalIgnoreCase))
        {
            return "zh-Hant";
        }

        if (string.Equals(code, "en", StringComparison.OrdinalIgnoreCase))
        {
            return "en";
        }

        return "zh-Hans";
    }

    private static string GetGreeting(string code) => code switch
    {
        "zh-Hant" => "您好",
        "en" => "Hello",
        _ => "你好"
    };

    private void LanguageButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string code })
        {
            return;
        }

        _selectedCode = NormalizeCode(code);
        UpdateSelectionVisuals(_selectedCode);
        PreviewStage(_selectedCode, animate: true);
        ApplySelectedLanguage(_selectedCode);
        RefreshLocalizedText();
    }

    private void LanguageButton_OnPointerEntered(object? sender, PointerEventArgs e)
    {
        if (sender is Button { Tag: string code })
        {
            PreviewStage(NormalizeCode(code), animate: true);
        }
    }

    private void LanguageButton_OnPointerExited(object? sender, PointerEventArgs e)
    {
        PreviewStage(_selectedCode, animate: true);
    }

    private void ButtonConfirm_OnClick(object? sender, RoutedEventArgs e)
    {
        ApplySelectedLanguage(_selectedCode);
        WelcomeWindow.WelcomeNavigateForwardCommand.Execute(this);
    }

    private void UpdateSelectionVisuals(string code)
    {
        BtnZhHans.Classes.Set("selected", code == "zh-Hans");
        BtnZhHant.Classes.Set("selected", code == "zh-Hant");
        BtnEn.Classes.Set("selected", code == "en");
    }

    private void PreviewStage(string code, bool animate)
    {
        ChipZhHans.Classes.Set("active", code == "zh-Hans");
        ChipZhHant.Classes.Set("active", code == "zh-Hant");
        ChipEn.Classes.Set("active", code == "en");

        var greeting = GetGreeting(code);
        if (GreetingText.Text == greeting)
        {
            return;
        }

        GreetingText.Text = greeting;
        if (animate)
        {
            GreetingText.Classes.Remove("flip");
            GreetingText.Classes.Add("flip");
        }
    }

    private void RefreshLocalizedText()
    {
        StepLayout.Title = Localization.LanguagePageTitle;
        StepLayout.Description = Localization.LanguagePageSubtitle;
        ButtonConfirm.Content = Localization.CommonNextStep;
        RecTextZhHans.Text = Localization.LanguageRecommendedBadge;
        RecTextZhHant.Text = Localization.LanguageRecommendedBadge;
        RecTextEn.Text = Localization.LanguageRecommendedBadge;
    }

    private void ApplySelectedLanguage(string languageCode)
    {
        if (ViewModel == null)
        {
            return;
        }

        var changed = !string.Equals(ViewModel.SettingsService.Settings.LanguageCode, languageCode, StringComparison.OrdinalIgnoreCase);
        ViewModel.SettingsService.Settings.LanguageCode = languageCode;
        LanguageService.ApplyCulture(languageCode);

        if (changed)
        {
            ViewModel.SettingsService.SaveSettings("OOBE 语言选择");
            var welcomeWindow = this.FindAncestorOfType<WelcomeWindow>();
            welcomeWindow?.ClearCachedPagesExcept(typeof(LanguagePage));
        }
    }
}
