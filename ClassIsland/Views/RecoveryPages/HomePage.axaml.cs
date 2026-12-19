using Avalonia.Controls;
using Avalonia.Interactivity;
using ClassIsland.Assets.Localization.Windows.UtilityWindows;
using ClassIsland.Core;
using ClassIsland.Core.Helpers.UI;
using ClassIsland.Services;
using ClassIsland.Services.WebDav;
using FluentAvalonia.UI.Controls;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using ClassIsland.Platforms.Abstraction;
using Path = System.IO.Path;

namespace ClassIsland.Views.RecoveryPages;

/// <summary>
/// HomePage.xaml 的交互逻辑
/// </summary>
public partial class HomePage : UserControl
{
    public FAFrame? MainFrame { get; init; }

    public HomePage()
    {
        InitializeComponent();
        if (AppBase.Current.PackagingType is "folder" or "folderClassic")
        {
            List<string> validInstallations;
            try
            {
                validInstallations = Directory.GetDirectories(CommonDirectories.AppPackageRoot)
                    .Where(dir =>
                        Path.GetFileName(dir).StartsWith("app", StringComparison.OrdinalIgnoreCase) &&
                        !File.Exists(Path.Combine(dir, ".destroy")) &&
                        !File.Exists(Path.Combine(dir, ".partial")) &&
                        File.Exists(Path.Combine(dir, "ClassFabric.Desktop" + AppBase.PlatformExecutableExtension)))
                    .ToList();
            }
            catch (Exception ex)
            {
                this.ShowErrorToast(string.Format(Localization.RecoveryCheckInstallationsFailedFmt, ex.Message) + Environment.NewLine + Localization.RecoveryRollbackUnavailableLine);
                validInstallations = new List<string>();
            }

            ButtonRollBack.IsEnabled = validInstallations.Count > 1;
        }
    }

    private void ButtonContinue_OnClick(object sender, RoutedEventArgs e)
    {
        AppBase.Current.Restart(["-m"]);
    }

    private void ButtonContinueSafe_OnClick(object sender, RoutedEventArgs e)
    {
        AppBase.Current.Restart(["-m", "--safe"]);
    }

    private void ButtonContinueDiagnostic_OnClick(object sender, RoutedEventArgs e)
    {
        AppBase.Current.Restart(["-m", "--diagnostic", "--verbose"]);
    }

    private void ButtonOpenLogFolder_OnClick(object sender, RoutedEventArgs e)
    {
        PlatformServices.LauncherService.LaunchPath(CommonDirectories.AppLogFolderPath);
    }

    private async void ButtonCleanTempFiles_OnClick(object sender, RoutedEventArgs e)
    {
        var result = await ContentDialogHelper.ShowConfirmationDialog(Localization.RecoveryCleanTempFiles, 
            Localization.RecoveryCleanTempFilesConfirm,
            root: TopLevel.GetTopLevel(this));
        if (!result)
        {
            return;
        }

        try
        {
            if (Directory.Exists(CommonDirectories.AppTempFolderPath))
            {
                Directory.Delete(CommonDirectories.AppTempFolderPath, true);
            }
            if (Directory.Exists(CommonDirectories.AppCacheFolderPath))
            {
                Directory.Delete(CommonDirectories.AppCacheFolderPath, true);
            }
            this.ShowSuccessToast(Localization.CommonOperationSucceededToast);
        }
        catch (Exception exception)
        {
            this.ShowErrorToast(Localization.RecoveryCleanTempFilesFailedToast, exception);
        }
    }

    private async void ButtonResetSettings_OnClick(object sender, RoutedEventArgs e)
    {
        var result = await ContentDialogHelper.ShowConfirmationDialog(Localization.RecoveryResetSettings,
            string.Format(Localization.RecoveryResetSettingsConfirmFmt, Environment.NewLine, Localization.RecoveryResetSettingsPhrase),
            Localization.RecoveryResetSettingsPhrase,
            root: TopLevel.GetTopLevel(this));
        if (!result)
        {
            return;
        }

        try
        {
            if (File.Exists(Path.Combine(CommonDirectories.AppRootFolderPath, "Settings.json")))
            {
                File.Delete(Path.Combine(CommonDirectories.AppRootFolderPath, "Settings.json"));
            }
            if (File.Exists(Path.Combine(CommonDirectories.AppRootFolderPath, "Settings.json.bak")))
            {
                File.Delete(Path.Combine(CommonDirectories.AppRootFolderPath, "Settings.json.bak"));
            }
            this.ShowSuccessToast(Localization.CommonOperationSucceededToast);
        }
        catch (Exception exception)
        {
            this.ShowErrorToast(Localization.RecoveryResetSettingsFailedToast, exception);
        }
    }

    private async void ButtonResetConfigs_OnClick(object sender, RoutedEventArgs e)
    {
        var result = await ContentDialogHelper.ShowConfirmationDialog(Localization.RecoveryResetConfigs,
            string.Format(Localization.RecoveryResetConfigsConfirmFmt, Environment.NewLine, Localization.RecoveryResetConfigsPhrase),
            Localization.RecoveryResetConfigsPhrase,
            root: TopLevel.GetTopLevel(this));
        if (!result)
        {
            return;
        }

        try
        {
            if (File.Exists(Path.Combine(CommonDirectories.AppRootFolderPath, "Settings.json")))
            {
                File.Delete(Path.Combine(CommonDirectories.AppRootFolderPath, "Settings.json"));
            }
            if (File.Exists(Path.Combine(CommonDirectories.AppRootFolderPath, "Settings.json.bak")))
            {
                File.Delete(Path.Combine(CommonDirectories.AppRootFolderPath, "Settings.json.bak"));
            }
            if (Directory.Exists(CommonDirectories.AppConfigPath))
            {
                Directory.Delete(CommonDirectories.AppConfigPath, true);
            }
            
            this.ShowSuccessToast(Localization.CommonOperationSucceededToast);
        }
        catch (Exception exception)
        {
            this.ShowErrorToast(Localization.RecoveryResetSettingsFailedToast, exception);
        }
    }

    private async void ButtonResetAll_OnClick(object sender, RoutedEventArgs e)
    {
        var result = await ContentDialogHelper.ShowConfirmationDialog(Localization.RecoveryResetAll,
            string.Format(Localization.RecoveryResetAllConfirmFmt, Environment.NewLine, Localization.RecoveryResetAllPhrase),
            Localization.RecoveryResetAllPhrase,
            root: TopLevel.GetTopLevel(this));
        if (!result)
        {
            return;
        }

        try
        {
            if (File.Exists(Path.Combine(CommonDirectories.AppRootFolderPath, "Settings.json")))
            {
                File.Delete(Path.Combine(CommonDirectories.AppRootFolderPath, "Settings.json"));
            }
            if (File.Exists(Path.Combine(CommonDirectories.AppRootFolderPath, "Settings.json.bak")))
            {
                File.Delete(Path.Combine(CommonDirectories.AppRootFolderPath, "Settings.json.bak"));
            }
            if (Directory.Exists(CommonDirectories.AppConfigPath))
            {
                Directory.Delete(CommonDirectories.AppConfigPath, true);
            }
            if (Directory.Exists(Path.Combine(CommonDirectories.AppRootFolderPath, "Profiles")))
            {
                Directory.Delete(Path.Combine(CommonDirectories.AppRootFolderPath, "Profiles"), true);
            }
            if (Directory.Exists(PluginService.PluginsRootPath))
            {
                Directory.Delete(PluginService.PluginsRootPath, true);
            }
            if (Directory.Exists(WebDavCredentialStore.SecretsDirectoryPath))
            {
                Directory.Delete(WebDavCredentialStore.SecretsDirectoryPath, true);
            }
            if (File.Exists(PendingBackupRestoreHelper.PendingRestoreFilePath))
            {
                File.Delete(PendingBackupRestoreHelper.PendingRestoreFilePath);
            }

            this.ShowSuccessToast(Localization.CommonOperationSucceededToast);
        }
        catch (Exception exception)
        {
            this.ShowErrorToast(Localization.RecoveryResetSettingsFailedToast, exception);
        }
    }

    private void ButtonRecoverBackup_OnClick(object sender, RoutedEventArgs e)
    {
        if (MainFrame != null)
        {
            MainFrame.Content = new RecoverBackupPage()
            {
                MainFrame = MainFrame,
                LastPage = this
            };
        }
    }

    private void ButtonRollBack_Onclick(object sender, RoutedEventArgs e)
    {
        //TODO:实现回滚功能(版本管理器)
        this.ShowToast(Localization.RecoveryFeatureInDevelopmentToast);
    }
}
