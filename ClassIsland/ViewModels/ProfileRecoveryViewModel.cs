using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using ClassIsland.Assets.Localization.Windows.UtilityWindows;
using ClassIsland.Models.Profile;
using ClassIsland.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace ClassIsland.ViewModels;

public partial class ProfileRecoveryViewModel : ObservableObject
{
    private readonly SettingsService _settingsService;
    private readonly ILogger<ProfileRecoveryViewModel> _logger;

    public string Message { get; }
    public bool CanSwitchProfile { get; }
    public ObservableCollection<string> Profiles { get; } = [];
    public string? ResultProfile { get; private set; }
    public bool RestoreBackupRequested { get; private set; }
    public event EventHandler? CloseRequested;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SelectProfileCommand))]
    private string? _selectedProfile;

    [ObservableProperty] private string _errorMessage = "";

    internal ProfileRecoveryViewModel(string rejectedProfile, bool isManaged, bool isDowngrade,
        SettingsService settingsService, ILogger<ProfileRecoveryViewModel> logger)
    {
        _settingsService = settingsService;
        _logger = logger;
        CanSwitchProfile = !isManaged;
        Message = isManaged
            ? Localization.ProfileRecoveryManagedMessage
            : isDowngrade
                ? Localization.ProfileRecoveryDowngradeMessage
                : Localization.ProfileRecoveryIncompleteMessage;
        if (isManaged)
            return;

        try
        {
            foreach (var path in Directory.EnumerateFiles(ProfileService.ProfilePath, "*.json").OrderBy(Path.GetFileName))
            {
                var name = Path.GetFileName(path);
                if (!string.Equals(name, Path.GetFileName(rejectedProfile), StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(name, "_management-profile.json", StringComparison.OrdinalIgnoreCase))
                    Profiles.Add(name);
            }
            if (Profiles.Count == 0)
                ErrorMessage = Localization.ProfileRecoveryNoOtherProfilesError;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "无法列出恢复时可用的档案。");
            ErrorMessage = Localization.ProfileRecoveryReadListError;
        }
    }

    private bool CanSelectProfile() => CanSwitchProfile && SelectedProfile != null && Profiles.Contains(SelectedProfile);

    [RelayCommand(CanExecute = nameof(CanSelectProfile))]
    private void SelectProfile()
    {
        if (!CanSelectProfile())
            return;
        try
        {
            ProfileService.ReadProfile(Path.Combine(ProfileService.ProfilePath, SelectedProfile!));
            CompleteSelection(SelectedProfile!);
        }
        catch (ProfileDowngradeException exception)
        {
            _logger.LogWarning(exception, "所选档案不支持当前版本。");
            ErrorMessage = Localization.ProfileRecoverySelectedTooNewError;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "无法使用所选档案。");
            ErrorMessage = Localization.ProfileRecoveryCannotUseSelectedError;
        }
    }

    [RelayCommand]
    private void CreateProfile()
    {
        if (!CanSwitchProfile)
            return;
        try
        {
            var name = $"{Localization.ProfileRecoveryNewProfileFilePrefix}-{Guid.NewGuid():N}.json";
            var path = Path.Combine(ProfileService.ProfilePath, name);
            var profile = ProfileService.CreateProfile(true);
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            {
                JsonSerializer.Serialize(stream, profile);
                stream.Flush(true);
            }
            Profiles.Add(name);
            SelectedProfile = name;
            CompleteSelection(name);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "无法新建恢复档案。");
            ErrorMessage = Localization.ProfileRecoveryCreateFailedError;
        }
    }

    private void CompleteSelection(string filename)
    {
        _settingsService.Settings.SelectedProfile = filename;
        _settingsService.SaveSettings("选择启动恢复档案。");
        ResultProfile = filename;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void RestoreBackup()
    {
        RestoreBackupRequested = true;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Exit() => CloseRequested?.Invoke(this, EventArgs.Empty);
}
