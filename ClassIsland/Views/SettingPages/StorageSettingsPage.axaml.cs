using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Abstractions.Services.Management;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Enums.SettingsWindow;
using ClassIsland.Core.Helpers.UI;
using ClassIsland.Models;
using ClassIsland.Models.WebDav;
using ClassIsland.Platforms.Abstraction;
using ClassIsland.Services;
using ClassIsland.Shared;
using ClassIsland.ViewModels.SettingsPages;
using ClassIsland.Assets.Localization.SettingsPage.Storage;
using FluentAvalonia.UI.Controls;
using Microsoft.Extensions.Logging;
using Path = System.IO.Path;

namespace ClassIsland.Views.SettingPages;

/// <summary>
/// StorageSettingsPage.xaml 的交互逻辑
/// </summary>
[Group("classisland.general")]
[SettingsPageInfo("storage", "存储", "\ue6b7", "\ue6b6", SettingsPageCategory.Internal)]
public partial class StorageSettingsPage : SettingsPageBase
{
    public StorageSettingsViewModel ViewModel { get; } = IAppHost.GetService<StorageSettingsViewModel>();

    public ILogger<StorageSettingsPage> Logger => ViewModel.Logger;

    private bool _isInitializing = true;

    public StorageSettingsPage()
    {
        ViewModel.SettingsService.Settings.BackupFilesSize = Helpers.StorageSizeHelper.FormatSize(Helpers.StorageSizeHelper.GetFolderStorageSize(Path.Combine(CommonDirectories.AppRootFolderPath, "Backups/")));
        ViewModel.LoadWebDavConfig();
        DataContext = this;
        InitializeComponent();
        _isInitializing = false;
    }

    private void StorageSettingsPage_OnUnloaded(object? sender, RoutedEventArgs e)
    {
        if (ViewModel.IsWebDavSupported)
        {
            TrySaveWebDavConfig(showSuccessToast: false, isAutoSave: true);
        }
    }

    private async void ButtonCreateBackup_OnClick(object sender, RoutedEventArgs e)
    {
        ViewModel.IsBackupFinished = false;
        ViewModel.IsBackingUp = true;
        try
        {
            await FileFolderService.CreateBackupAsync();
            ViewModel.IsBackupFinished = true;
            this.ShowSuccessToast(Localization.BackupSucceedToolTip);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "无法创建备份。");
            this.ShowErrorToast(Localization.CreateBackupFailedTitle, exception);
        }
        ViewModel.IsBackingUp = false;
    }

    private void ButtonViewBackupFiles_OnClick(object sender, RoutedEventArgs e)
    {
        try
        {
            PlatformServices.LauncherService.LaunchPath(Path.Combine(CommonDirectories.AppRootFolderPath, "Backups"));
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "无法浏览备份文件。");
            this.ShowErrorToast(Localization.ViewBackupFilesFailed, exception);
        }
    }

    private async void ButtonRecoverBackup_OnClick(object sender, RoutedEventArgs e)
    {
        if (!await ViewModel.ManagementService.AuthorizeByLevel(ViewModel.ManagementService.CredentialConfig.ExitApplicationAuthorizeLevel))
        {
            return;
        }
        AppBase.Current.Restart(["-m", "-r"]);
    }

    private WebDavBackupConfig? TrySaveWebDavConfig(bool showSuccessToast, bool isAutoSave = false)
    {
        if (isAutoSave && ViewModel.IsWebDavConfigLoadFailed)
        {
            // 原配置文件读取失败时严禁自动覆盖落盘，避免用空表单冲掉用户真实配置。
            return null;
        }

        try
        {
            var config = ViewModel.SaveWebDavConfig();
            if (showSuccessToast)
            {
                this.ShowSuccessToast(Localization.WebDavConfigSavedToast);
            }
            return config;
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "保存 WebDAV 配置失败。");
            this.ShowErrorToast(Localization.WebDavConfigSaveFailedTitle, exception);
            return null;
        }
    }

    private WebDavBackupConfig? GetConfigForOperation()
    {
        if (ViewModel.IsWebDavConfigLoadFailed)
        {
            // 读取失败锁定态下仅用当前表单内存副本执行测试/浏览操作，不覆盖原配置文件。
            return ViewModel.BuildWebDavConfig();
        }

        return TrySaveWebDavConfig(showSuccessToast: false, isAutoSave: true);
    }

    private void ButtonReloadWebDavConfig_OnClick(object sender, RoutedEventArgs e)
    {
        _isInitializing = true;
        try
        {
            var ok = ViewModel.LoadWebDavConfig();
            if (!ok)
            {
                this.ShowErrorToast(Localization.WebDavConfigLoadFailedTitle);
            }
        }
        finally
        {
            _isInitializing = false;
        }
    }

    private void ToggleWebDavEnabled_OnIsCheckedChanged(object? sender, RoutedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }
        TrySaveWebDavConfig(showSuccessToast: false, isAutoSave: true);
    }

    private void ToggleWebDavAutoUpload_OnIsCheckedChanged(object? sender, RoutedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }
        TrySaveWebDavConfig(showSuccessToast: false, isAutoSave: true);
    }

    private void ButtonSaveWebDavConfig_OnClick(object sender, RoutedEventArgs e)
    {
        TrySaveWebDavConfig(showSuccessToast: true, isAutoSave: false);
    }

    private async void ButtonTestWebDavConnection_OnClick(object sender, RoutedEventArgs e)
    {
        var config = GetConfigForOperation();
        if (config == null)
        {
            return;
        }

        ViewModel.IsWebDavTesting = true;
        try
        {
            var result = await ViewModel.WebDavBackupService.TestConnectionAsync(config);
            if (result.Success)
            {
                this.ShowSuccessToast(result.Message);
            }
            else
            {
                this.ShowErrorToast(result.Message);
            }
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "测试 WebDAV 连接失败。");
            this.ShowErrorToast(Localization.WebDavTestFailedTitle, exception);
        }
        finally
        {
            ViewModel.IsWebDavTesting = false;
        }
    }

    private async void ButtonWebDavUploadNow_OnClick(object sender, RoutedEventArgs e)
    {
        var config = GetConfigForOperation();
        if (config == null)
        {
            return;
        }

        ViewModel.IsWebDavBusy = true;
        try
        {
            var result = await ViewModel.WebDavBackupService.BackupAndUploadAsync(isAuto: false, overrideConfig: config);
            ViewModel.RefreshWebDavStatus();
            if (result.Success)
            {
                this.ShowSuccessToast(result.Message);
            }
            else
            {
                this.ShowErrorToast(result.Message);
            }
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "上传 WebDAV 备份失败。");
            this.ShowErrorToast(Localization.WebDavUploadFailedTitle, exception);
        }
        finally
        {
            ViewModel.IsWebDavBusy = false;
        }
    }

    private async void ButtonOpenWebDavDrawer_OnClick(object sender, RoutedEventArgs e)
    {
        var config = GetConfigForOperation();
        if (config == null)
        {
            return;
        }

        OpenDrawer("WebDavBackupsDrawer");
        await LoadRemoteBackupsAsync(config);
    }

    private async void ButtonRefreshWebDavList_OnClick(object sender, RoutedEventArgs e)
    {
        var config = GetConfigForOperation();
        if (config == null)
        {
            return;
        }

        await LoadRemoteBackupsAsync(config);
    }

    private async Task LoadRemoteBackupsAsync(WebDavBackupConfig config)
    {
        ViewModel.IsWebDavLoadingList = true;
        ViewModel.WebDavListErrorMessage = "";
        try
        {
            var (result, items) = await ViewModel.WebDavBackupService.ListRemoteBackupsAsync(config);
            ViewModel.RemoteBackups.Clear();
            ViewModel.SelectedRemoteBackup = null;
            if (!result.Success)
            {
                ViewModel.WebDavListErrorMessage = result.Message;
                return;
            }

            foreach (var item in items)
            {
                ViewModel.RemoteBackups.Add(item);
            }
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "获取 WebDAV 远端备份列表失败。");
            ViewModel.WebDavListErrorMessage = Localization.WebDavListFailedTitle;
        }
        finally
        {
            ViewModel.IsWebDavLoadingList = false;
        }
    }

    private async void ButtonDeleteWebDavBackup_OnClick(object sender, RoutedEventArgs e)
    {
        var selected = ViewModel.SelectedRemoteBackup;
        if (selected == null)
        {
            return;
        }

        var confirm = await new FAContentDialog
        {
            Title = Localization.WebDavDeleteConfirmTitle,
            Content = new TextBlock
            {
                Text = string.Format(Localization.WebDavDeleteConfirmMessageFmt, selected.FileName),
                TextWrapping = TextWrapping.Wrap
            },
            PrimaryButtonText = Localization.WebDavDeleteConfirmButton,
            SecondaryButtonText = Localization.WebDavDialogCancel,
            DefaultButton = FAContentDialogButton.Secondary
        }.ShowAsync(TopLevel.GetTopLevel(this));

        if (confirm != FAContentDialogResult.Primary)
        {
            return;
        }

        var config = GetConfigForOperation();
        if (config == null)
        {
            return;
        }

        ViewModel.IsWebDavBusy = true;
        try
        {
            var result = await ViewModel.WebDavBackupService.DeleteRemoteBackupAsync(selected.FileName, config);
            if (result.Success)
            {
                ViewModel.RemoteBackups.Remove(selected);
                ViewModel.SelectedRemoteBackup = null;
                this.ShowSuccessToast(result.Message);
            }
            else
            {
                this.ShowErrorToast(result.Message);
            }
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "删除 WebDAV 远端备份失败。");
            this.ShowErrorToast(Localization.WebDavDeleteFailedTitle, exception);
        }
        finally
        {
            ViewModel.IsWebDavBusy = false;
        }
    }

    private async void ButtonRestoreWebDavBackup_OnClick(object sender, RoutedEventArgs e)
    {
        var selected = ViewModel.SelectedRemoteBackup;
        if (selected == null)
        {
            return;
        }

        if (!await ViewModel.ManagementService.AuthorizeByLevel(ViewModel.ManagementService.CredentialConfig.ExitApplicationAuthorizeLevel))
        {
            return;
        }

        var modeText = ViewModel.WebDavRestoreMode == 1
            ? Localization.WebDavRestoreModeClean
            : Localization.WebDavRestoreModeMerge;

        var confirm = await new FAContentDialog
        {
            Title = Localization.WebDavRestoreConfirmTitle,
            Content = new TextBlock
            {
                Text = string.Format(Localization.WebDavRestoreConfirmMessageFmt, selected.FileName, modeText),
                TextWrapping = TextWrapping.Wrap
            },
            PrimaryButtonText = Localization.WebDavRestoreConfirmButton,
            SecondaryButtonText = Localization.WebDavDialogCancel,
            DefaultButton = FAContentDialogButton.Secondary
        }.ShowAsync(TopLevel.GetTopLevel(this));

        if (confirm != FAContentDialogResult.Primary)
        {
            return;
        }

        var config = GetConfigForOperation();
        if (config == null)
        {
            return;
        }

        ViewModel.IsWebDavBusy = true;
        try
        {
            var result = await ViewModel.WebDavBackupService.StageRemoteRestoreAsync(selected, ViewModel.WebDavRestoreMode, config);
            if (result.Success)
            {
                this.ShowSuccessToast(result.Message);
                AppBase.Current.Restart(["-m"], true);
            }
            else
            {
                this.ShowErrorToast(result.Message);
            }
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "准备 WebDAV 远端恢复失败。");
            this.ShowErrorToast(Localization.WebDavRestoreFailedTitle, exception);
        }
        finally
        {
            ViewModel.IsWebDavBusy = false;
        }
    }
}
