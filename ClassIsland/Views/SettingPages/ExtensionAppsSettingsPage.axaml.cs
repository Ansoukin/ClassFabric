using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Enums.SettingsWindow;
using ClassIsland.Core.Helpers.UI;
using ClassIsland.Core.Icons;
using ClassIsland.Shared;
using ClassIsland.Suite.Protocol.Models;
using ClassIsland.Suite.Ui.Controls;
using ClassIsland.ViewModels.SettingsPages;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Views.SettingPages;

[SettingsPageInfo("classisland.extension-apps", "拓展应用", FluentIcons.AppsAddInRegular, FluentIcons.AppsAddInFilled, SettingsPageCategory.External)]
public partial class ExtensionAppsSettingsPage : SettingsPageBase
{
    /// <summary>
    /// 窗口层叠策略已由本页顶部宿主策略统一接管，隐藏对端声明中的重复项以避免配置冲突。
    /// </summary>
    private static readonly IReadOnlySet<string> HostManagedHiddenKeys =
        new HashSet<string>(StringComparer.Ordinal) { "window.zOrderPolicy" };

    public ExtensionAppsSettingsViewModel ViewModel { get; }

    private CancellationTokenSource? _loadCts;
    private bool _subscribed;
    private bool _suppressSelectionReload;

    public ExtensionAppsSettingsPage()
    {
        ViewModel = IAppHost.GetService<ExtensionAppsSettingsViewModel>();
        DataContext = this;
        InitializeComponent();
        SettingsRenderer.HiddenKeys = HostManagedHiddenKeys;
        SettingsRenderer.UseTabbedSections = true;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (!_subscribed)
        {
            _subscribed = true;
            ViewModel.PropertyChanged += OnViewModelPropertyChanged;
            ViewModel.SettingsService.Settings.PropertyChanged += OnHostSettingsPropertyChanged;
            ViewModel.SuiteBusHostService.PeersChanged += OnPeersChanged;
        }

        ViewModel.UpdateOverlayPolicyDescription();
        _ = RefreshAndReloadAsync();
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        if (_subscribed)
        {
            _subscribed = false;
            ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            ViewModel.SettingsService.Settings.PropertyChanged -= OnHostSettingsPropertyChanged;
            ViewModel.SuiteBusHostService.PeersChanged -= OnPeersChanged;
        }

        CancelPendingLoad();
    }

    private void OnHostSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Models.Settings.SuiteIslandOverlayPolicy))
        {
            Dispatcher.UIThread.Post(ViewModel.UpdateOverlayPolicyDescription);
        }
        else if (e.PropertyName == nameof(Models.Settings.LanguageCode))
        {
            Dispatcher.UIThread.Post(() =>
                SettingsRenderer.UpdateLanguage(ViewModel.SettingsService.Settings.LanguageCode));
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ExtensionAppsSettingsViewModel.SelectedApp) && !_suppressSelectionReload)
        {
            _ = ReloadSelectedConfigAsync();
        }
    }

    private void OnPeersChanged(object? sender, IReadOnlyList<SuitePeerAvailability> peers)
    {
        Dispatcher.UIThread.Post(() => _ = RefreshAndReloadAsync(keepSelection: true));
    }

    private async Task RefreshAndReloadAsync(bool keepSelection = true)
    {
        var previousId = keepSelection ? ViewModel.SelectedApp?.AppId : null;
        _suppressSelectionReload = true;
        try
        {
            await ViewModel.RefreshAppsAsync(previousId);
        }
        finally
        {
            _suppressSelectionReload = false;
        }

        await ReloadSelectedConfigAsync();
    }

    private async Task ReloadSelectedConfigAsync()
    {
        CancelPendingLoad();
        _loadCts = new CancellationTokenSource();
        var ct = _loadCts.Token;

        await ViewModel.LoadSelectedAppConfigAsync(ct);
        if (ct.IsCancellationRequested)
        {
            return;
        }

        if (ViewModel.HasLoadedSchema && ViewModel.CurrentSchema is not null)
        {
            SettingsRenderer.Load(
                ViewModel.CurrentSchema,
                ViewModel.CurrentValues,
                ViewModel.SettingsService.Settings.LanguageCode);
        }
    }

    private void CancelPendingLoad()
    {
        if (_loadCts is null)
        {
            return;
        }

        try
        {
            _loadCts.Cancel();
        }
        catch
        {
            // 忽略取消竞态。
        }
        finally
        {
            _loadCts.Dispose();
            _loadCts = null;
        }
    }

    private async void ButtonRefresh_OnClick(object? sender, RoutedEventArgs e)
    {
        await RefreshAndReloadAsync(keepSelection: true);
    }

    private void ButtonOpenNotificationSettings_OnClick(object? sender, RoutedEventArgs e)
    {
        ViewModel.UriNavigationService.NavigateWrapped(new Uri("classisland://app/settings/notification"));
    }

    private async void ButtonLaunchSelectedApp_OnClick(object? sender, RoutedEventArgs e)
    {
        var app = ViewModel.SelectedApp;
        if (app is null)
        {
            return;
        }

        var ok = await ViewModel.SuiteBusHostService.LaunchPeerAsync(app.AppId);
        if (ok)
        {
            this.ShowSuccessToast($"正在启动 {app.DisplayName}...");
        }
        else
        {
            this.ShowErrorToast($"无法启动 {app.DisplayName}，请检查程序是否存在。");
        }
    }

    private async void ButtonOpenFullSettings_OnClick(object? sender, RoutedEventArgs e)
    {
        var app = ViewModel.SelectedApp;
        if (app is null)
        {
            return;
        }

        var ok = await ViewModel.SuiteBusHostService.LaunchPeerAsync(app.AppId, "--open-settings");
        if (!ok)
        {
            this.ShowErrorToast($"无法打开 {app.DisplayName} 的完整设置，请确认程序路径有效。");
        }
    }

    private async void ButtonQuickAction_OnClick(object? sender, RoutedEventArgs e)
    {
        var app = ViewModel.SelectedApp;
        if (app is null || sender is not Button { Tag: ExtensionAppQuickActionItem quickAction })
        {
            return;
        }

        var res = await ViewModel.SuiteBusHostService.InvokePeerActionOrLaunchAsync(
            app.AppId,
            new SuiteActionInvokeRequest(quickAction.CapabilityId, quickAction.ArgsJson),
            allowColdLaunch: true);

        if (res.Succeeded)
        {
            this.ShowSuccessToast($"已触发：{quickAction.Label}");
        }
        else
        {
            this.ShowErrorToast(string.IsNullOrWhiteSpace(res.Error) ? $"执行「{quickAction.Label}」失败。" : res.Error);
        }
    }

    private void ButtonOpenDataDirectory_OnClick(object? sender, RoutedEventArgs e)
    {
        var dir = ViewModel.SelectedApp?.DataDir;
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
        {
            this.ShowWarningToast("数据目录尚未创建或不存在。");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = dir,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ViewModel.Logger.LogWarning(ex, "打开拓展应用数据目录失败：{Dir}", dir);
            this.ShowErrorToast("无法打开数据目录。");
        }
    }

    private async void ButtonLocateAppExecutable_OnClick(object? sender, RoutedEventArgs e)
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null)
        {
            return;
        }

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "选择拓展应用程序",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("可执行程序") { Patterns = ["*.exe"] }
            ]
        });

        var path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = path,
                WorkingDirectory = Path.GetDirectoryName(path) ?? string.Empty,
                UseShellExecute = true
            });
            this.ShowSuccessToast("已启动所选程序，完成初始化后将自动出现在此页面。");
            await Task.Delay(1200);
            await RefreshAndReloadAsync(keepSelection: false);
        }
        catch (Exception ex)
        {
            ViewModel.Logger.LogWarning(ex, "手动启动拓展应用程序失败：{Path}", path);
            this.ShowErrorToast("无法启动所选程序，请确认文件完整且具有运行权限。");
        }
    }

    private async void SettingsRenderer_OnSettingValueChanged(object? sender, SuiteSettingChangedEventArgs e)
    {
        var (succeeded, permissionDenied, feedback) = await ViewModel.ApplySettingChangeAsync(e.Key, e.Value);
        if (!succeeded)
        {
            if (!string.IsNullOrWhiteSpace(feedback))
            {
                this.ShowWarningToast(feedback);
            }

            if (permissionDenied)
            {
                await ReloadSelectedConfigAsync();
            }
            return;
        }

        if (!string.IsNullOrWhiteSpace(feedback))
        {
            this.ShowSuccessToast(feedback);
        }
    }

    private async void SettingsRenderer_OnActionInvoked(object? sender, SuiteActionInvokedEventArgs e)
    {
        var app = ViewModel.SelectedApp;
        if (app is null)
        {
            return;
        }

        var res = await ViewModel.SuiteBusHostService.InvokePeerActionOrLaunchAsync(
            app.AppId,
            new SuiteActionInvokeRequest(e.ActionKey),
            allowColdLaunch: true);

        if (res.Succeeded)
        {
            this.ShowSuccessToast("已向拓展应用发送操作请求。");
        }
        else
        {
            this.ShowWarningToast(string.IsNullOrWhiteSpace(res.Error) ? "暂时无法执行该操作，请先启动拓展应用。" : res.Error);
        }
    }
}
