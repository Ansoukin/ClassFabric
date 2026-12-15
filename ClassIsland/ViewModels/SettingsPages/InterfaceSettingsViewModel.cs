using System.Threading;
using System.Threading.Tasks;
using ClassIsland.Assets.Localization.SettingsPage.Interface;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Platforms.Abstraction.Services;
using ClassIsland.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ClassIsland.ViewModels.SettingsPages;

public partial class InterfaceSettingsViewModel(SettingsService settingsService, IAccentPickerService accentPicker,
    IScreenshotService? screenshotService = null) : ObservableRecipient
{
    [ObservableProperty] private bool _isSelectingBackgroundImage;
    [ObservableProperty] private string _backgroundImageError = "";

    [ObservableProperty] private string? _accentError;

    public SettingsService SettingsService { get; } = settingsService;
    public IAccentPickerService AccentPicker { get; } = accentPicker;
    public IScreenshotService? ScreenshotService { get; } = screenshotService;
    public bool CanBrowseWallpaperWindows => ScreenshotService != null;

    public async Task RefreshAccentAsync(CancellationToken cancellationToken = default)
    {
        var settings = SettingsService.Settings;
        var source = settings.ColorSource;
        var windowClass = settings.WallpaperClassName;
        var compatibility = settings.IsFallbackModeEnabled;
        var monitor = settings.WindowDockingMonitorIndex;
        AccentError = null;
        var result = await AccentPicker.RefreshAsync(cancellationToken);
        if (settings != SettingsService.Settings || source != settings.ColorSource ||
            windowClass != settings.WallpaperClassName || compatibility != settings.IsFallbackModeEnabled ||
            monitor != settings.WindowDockingMonitorIndex)
            return;

        AccentError = result.Status switch
        {
            AccentPickStatus.Failed when source == 3 => Localization.AccentErrorScreenFailed,
            AccentPickStatus.Failed when CanBrowseWallpaperWindows && !compatibility =>
                Localization.AccentErrorWallpaperWindowFailed,
            AccentPickStatus.Failed => Localization.AccentErrorWallpaperFailed,
            AccentPickStatus.Unavailable => Localization.AccentErrorUnavailable,
            _ => null
        };
    }
}
