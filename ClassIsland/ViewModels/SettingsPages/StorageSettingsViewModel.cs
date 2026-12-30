using System;
using System.Collections.ObjectModel;
using ClassIsland.Assets.Localization.SettingsPage.Storage;
using ClassIsland.Core.Abstractions.Services.Management;
using ClassIsland.Models.WebDav;
using ClassIsland.Services;
using ClassIsland.Services.WebDav;
using ClassIsland.Views.SettingPages;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace ClassIsland.ViewModels.SettingsPages;

public partial class StorageSettingsViewModel(
    FileFolderService fileFolderService,
    SettingsService settingsService,
    ILogger<StorageSettingsPage> logger,
    IManagementService managementService,
    WebDavBackupService webDavBackupService) : ObservableRecipient
{
    public FileFolderService FileFolderService { get; } = fileFolderService;
    public SettingsService SettingsService { get; } = settingsService;
    public ILogger<StorageSettingsPage> Logger { get; } = logger;
    public IManagementService ManagementService { get; } = managementService;
    public WebDavBackupService WebDavBackupService { get; } = webDavBackupService;

    public bool IsWebDavSupported => WebDavBackupService.IsSupportedPlatform;

    [ObservableProperty] private bool _isBackingUp = false;
    [ObservableProperty] private bool _isBackupFinished = false;

    [ObservableProperty] private bool _webDavIsEnabled = false;
    [ObservableProperty] private string _webDavServerUrl = "";
    [ObservableProperty] private string _webDavUsername = "";
    [ObservableProperty] private string _webDavPassword = "";
    [ObservableProperty] private string _webDavRemoteDirectory = "/ClassFabric/Backups";
    [ObservableProperty] private string _webDavDeviceName = Environment.MachineName;
    [ObservableProperty] private bool _webDavIsAutoUploadEnabled = false;
    [ObservableProperty] private int _webDavAutoUploadIntervalDays = 3;
    [ObservableProperty] private int _webDavRemoteAutoBackupLimit = 10;
    [ObservableProperty] private int _webDavRemoteAutoBackupMaxAgeDays = 60;
    [ObservableProperty] private bool _webDavIncludeExtensionApps = true;
    [ObservableProperty] private string _webDavLastAutoUploadTimeText = Localization.WebDavNeverUploaded;
    [ObservableProperty] private string _webDavLastManualUploadTimeText = Localization.WebDavNeverUploaded;
    [ObservableProperty] private string _webDavLastErrorMessage = "";

    [ObservableProperty] private bool _isWebDavBusy = false;
    [ObservableProperty] private bool _isWebDavTesting = false;
    [ObservableProperty] private bool _isWebDavLoadingList = false;
    [ObservableProperty] private bool _isWebDavConfigLoadFailed = false;
    [ObservableProperty] private string _webDavListErrorMessage = "";
    [ObservableProperty] private int _webDavRestoreMode = 0;
    [ObservableProperty] private WebDavRemoteBackupItem? _selectedRemoteBackup;

    public ObservableCollection<WebDavRemoteBackupItem> RemoteBackups { get; } = [];

    private DateTime? _lastAutoUploadTime;
    private DateTime? _lastManualUploadTime;

    public bool LoadWebDavConfig()
    {
        if (!IsWebDavSupported)
        {
            return true;
        }

        var loadResult = WebDavBackupService.TryLoadConfig();
        IsWebDavConfigLoadFailed = loadResult.IsLoadFailed;
        var config = loadResult.Config;
        WebDavIsEnabled = config.IsEnabled;
        WebDavServerUrl = config.ServerUrl;
        WebDavUsername = config.Username;
        WebDavPassword = config.Password;
        WebDavRemoteDirectory = string.IsNullOrWhiteSpace(config.RemoteDirectory)
            ? "/ClassFabric/Backups"
            : config.RemoteDirectory;
        WebDavDeviceName = string.IsNullOrWhiteSpace(config.DeviceName)
            ? Environment.MachineName
            : config.DeviceName;
        WebDavIsAutoUploadEnabled = config.IsAutoUploadEnabled;
        WebDavAutoUploadIntervalDays = Math.Max(1, config.AutoUploadIntervalDays);
        WebDavRemoteAutoBackupLimit = Math.Max(0, config.RemoteAutoBackupLimit);
        WebDavRemoteAutoBackupMaxAgeDays = Math.Max(0, config.RemoteAutoBackupMaxAgeDays);
        WebDavIncludeExtensionApps = config.IncludeExtensionApps;
        ApplyStatusFromConfig(config);
        return !loadResult.IsLoadFailed;
    }

    public void RefreshWebDavStatus()
    {
        if (!IsWebDavSupported)
        {
            return;
        }

        var loadResult = WebDavBackupService.TryLoadConfig();
        if (loadResult.Status == WebDavConfigLoadStatus.Loaded)
        {
            ApplyStatusFromConfig(loadResult.Config);
        }
    }

    public WebDavBackupConfig BuildWebDavConfig()
    {
        return new WebDavBackupConfig
        {
            IsEnabled = WebDavIsEnabled,
            ServerUrl = WebDavServerUrl?.Trim() ?? "",
            Username = WebDavUsername?.Trim() ?? "",
            Password = WebDavPassword ?? "",
            RemoteDirectory = string.IsNullOrWhiteSpace(WebDavRemoteDirectory)
                ? "/ClassFabric/Backups"
                : WebDavRemoteDirectory.Trim(),
            DeviceName = string.IsNullOrWhiteSpace(WebDavDeviceName)
                ? Environment.MachineName
                : WebDavDeviceName.Trim(),
            IsAutoUploadEnabled = WebDavIsAutoUploadEnabled,
            AutoUploadIntervalDays = Math.Max(1, WebDavAutoUploadIntervalDays),
            RemoteAutoBackupLimit = Math.Max(0, WebDavRemoteAutoBackupLimit),
            RemoteAutoBackupMaxAgeDays = Math.Max(0, WebDavRemoteAutoBackupMaxAgeDays),
            IncludeExtensionApps = WebDavIncludeExtensionApps,
            LastAutoUploadTime = _lastAutoUploadTime,
            LastManualUploadTime = _lastManualUploadTime,
            LastErrorMessage = WebDavLastErrorMessage
        };
    }

    public WebDavBackupConfig SaveWebDavConfig()
    {
        var loadResult = WebDavBackupService.TryLoadConfig();
        if (loadResult.Status == WebDavConfigLoadStatus.Loaded)
        {
            _lastAutoUploadTime = loadResult.Config.LastAutoUploadTime;
            _lastManualUploadTime = loadResult.Config.LastManualUploadTime;
            WebDavLastErrorMessage = loadResult.Config.LastErrorMessage;
        }

        var config = BuildWebDavConfig();
        WebDavBackupService.SaveConfig(config);
        IsWebDavConfigLoadFailed = false;
        return config;
    }

    private void ApplyStatusFromConfig(WebDavBackupConfig config)
    {
        _lastAutoUploadTime = config.LastAutoUploadTime;
        _lastManualUploadTime = config.LastManualUploadTime;
        WebDavLastAutoUploadTimeText = config.LastAutoUploadTime?.ToString("yyyy-MM-dd HH:mm:ss")
            ?? Localization.WebDavNeverUploaded;
        WebDavLastManualUploadTimeText = config.LastManualUploadTime?.ToString("yyyy-MM-dd HH:mm:ss")
            ?? Localization.WebDavNeverUploaded;
        WebDavLastErrorMessage = config.LastErrorMessage ?? "";
    }
}
