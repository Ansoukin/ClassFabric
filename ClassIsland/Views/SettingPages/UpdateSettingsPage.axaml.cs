using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Mime;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Platform;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Extensions;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Enums.SettingsWindow;
using ClassIsland.Enums.AppUpdating;
using ClassIsland.Models.Update;
using ClassIsland.Services.AppUpdating;
using ClassIsland.Services.AppUpdating.Sources;
using ClassIsland.Shared;
using Microsoft.Extensions.Logging;
using ClassIsland.Shared.Enums;
using ClassIsland.ViewModels.SettingsPages;
using ClassIsland.Assets.Localization.SettingsPage.Update;
using DynamicData.Binding;
using FluentAvalonia.UI.Controls;
using ReactiveUI;

namespace ClassIsland.Views.SettingPages;

[SettingsPageInfo("update", "更新", "\ue161", "\ue160", SettingsPageCategory.Internal)]
public partial class UpdateSettingsPage : SettingsPageBase
{
    private IDisposable? _updateSettingsObserver;
    private IDisposable? _newVersionChangeLogObserver;
    private IDisposable? _distributionMetadataObserver;
    
    public UpdateSettingsPageViewModel ViewModel { get; } = IAppHost.GetService<UpdateSettingsPageViewModel>();

    public static readonly FuncValueConverter<UpdateStatus, string> UpdateStatusToIconGlyphConverter =
        new(x => x switch
        {
            UpdateStatus.UpToDate => "\ue1a1",
            UpdateStatus.UpdateAvailable => "\ue161",
            UpdateStatus.UpdateDownloaded => "\ue0d3",
            UpdateStatus.UpdateDeployed => "\ue163",
            _ => ""
        });
    
    public static readonly FuncValueConverter<UpdateStatus, string> UpdateStatusToMessageConverter =
        new(x => x switch
        {
            UpdateStatus.UpToDate => Localization.StatusUpToDate,
            UpdateStatus.UpdateAvailable => Localization.StatusUpdateAvailable,
            UpdateStatus.UpdateDownloaded => Localization.StatusUpdateDownloaded,
            UpdateStatus.UpdateDeployed => Localization.StatusUpdateDeployed,
            _ => ""
        });
    
    public static readonly FuncValueConverter<UpdateWorkingStatus, string> UpdateWorkingStatusToMessageConverter =
        new(x => x switch
        {
            UpdateWorkingStatus.Idle => Localization.WorkingStatusIdle,
            UpdateWorkingStatus.CheckingUpdates => Localization.WorkingStatusCheckingUpdates,
            UpdateWorkingStatus.DownloadingUpdates => Localization.WorkingStatusDownloadingUpdates,
            UpdateWorkingStatus.ExtractingUpdates => Localization.WorkingStatusExtractingUpdates,
            _ => "???"
        });

    public static readonly FuncValueConverter<DownloadState, string> DownloadStateToMessageConverter =
        new(x => x switch
        {
            DownloadState.Pending => Localization.DownloadStatePending,
            DownloadState.Downloading => Localization.DownloadStateDownloading,
            DownloadState.Completed => Localization.DownloadStateCompleted,
            DownloadState.Error => Localization.DownloadStateError,
            _ => "???"
        });
    
    public UpdateSettingsPage()
    {
        DataContext = this;
        InitializeComponent();
    }
    
    private async void ButtonCheckUpdate_OnClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.UpdateService.CheckUpdateAsync();
    }

    private async void ButtonDownloadUpdate_OnClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.UpdateService.DownloadUpdateAsync();
        if (ViewModel.SettingsService.Settings.LastUpdateStatus == UpdateStatus.UpdateDownloaded)
        {
            await ViewModel.UpdateService.ExtractUpdateAsync();
        }
    }

    private void UpdateChannelInfo()
    {
        var settings = ViewModel.SettingsService.Settings;
        ViewModel.SelectedChannel =
            ViewModel.UpdateService.DistributionMetadata.Channels.TryGetValue(
                settings.SelectedUpdateChannelV3, out var v1)
                ? v1
                : ViewModel.SelectedChannel;
        var sourceId = UpdateSourceIds.Normalize(settings.UpdateSourceId);
        if ((sourceId == UpdateSourceIds.GitHub || sourceId == UpdateSourceIds.GitCode) &&
            GitHubUpdateSource.IsGitHubChannelGuid(settings.SelectedUpdateChannelV3))
        {
            settings.GitHubUpdateChannel =
                GitHubUpdateSource.GetChannelIdFromGuid(settings.SelectedUpdateChannelV3);
        }
    }

    /// <summary>
    /// 更新通道列表是整体替换的字典。实测（Avalonia 12.1.1）在替换 <c>ItemsSource</c> 后，
    /// 下拉框会呈现新列表，但把选中项重置为空且不会按绑定源自动重新对齐，因此替换后必须显式对齐一次。
    /// 触发点：页面 <c>Loaded</c>、下拉框自身 <c>Loaded</c>、以及 <c>DistributionMetadata</c> 被替换时。
    /// </summary>
    private void AlignSelectedUpdateChannel()
    {
        UpdateChannelComboBox.SelectedValue = ViewModel.SettingsService.Settings.SelectedUpdateChannelV3;
    }

    /// <summary>
    /// 下拉框自身实例化完成后补一次对齐。新装（无缓存）时通道列表是「从空变满」的，页面 <c>Loaded</c> 里的对齐
    /// 有可能发生在该控件拿到 <c>DataContext</c> 之前而落空（Avalonia 不会在 ItemsSource 变化后重新解析
    /// <c>SelectedValue</c>），因此必须在控件自己的 <c>Loaded</c> 上再补一次。
    /// </summary>
    private void UpdateChannelComboBox_OnLoaded(object? sender, RoutedEventArgs e)
    {
        AlignSelectedUpdateChannel();
    }

    private void UpdateNewVersionChangeLog()
    {
        if (ViewModel.SettingsService.Settings.LastUpdateStatus == UpdateStatus.UpToDate)
        {
            ViewModel.NewVersionChangelogPanelDocument = null;
            ViewModel.NewVersionChangeLogDocument = "";
            return;
        }

        var raw = ViewModel.UpdateService.DistributionInfo.ChangeLog;
        var parsed = ChangeLogParser.Parse(raw);
        if (parsed.Sections.Count > 0 || parsed.Notices.Count > 0)
        {
            parsed.ReleaseTag = ViewModel.UpdateService.DistributionInfo.Version;
            if (string.IsNullOrWhiteSpace(parsed.Version))
            {
                parsed.Version = !string.IsNullOrWhiteSpace(ViewModel.UpdateService.DistributionInfo.FriendlyVersion)
                    ? ViewModel.UpdateService.DistributionInfo.FriendlyVersion
                    : ViewModel.UpdateService.DistributionInfo.Version;
            }
            ViewModel.NewVersionChangelogPanelDocument = parsed;
            ViewModel.NewVersionChangeLogDocument = "";
            return;
        }

        ViewModel.NewVersionChangelogPanelDocument = null;
        ViewModel.NewVersionChangeLogDocument = CleanChangeLog(raw);
    }

    private void Control_OnLoaded(object? sender, RoutedEventArgs e)
    {
        ViewModel.UpdateService.RefreshLocalChannelMetadata();
        UpdateChannelInfo();
        AlignSelectedUpdateChannel();
        UpdateNewVersionChangeLog();
        // 后台预热更新日志索引与最新版正文，打开抽屉即可直达内容（骨架屏只兜首次极端情况）
        _ = EnsureChangelogIndexLoadedAsync();
        _updateSettingsObserver ??= ViewModel.SettingsService.Settings
            .ObservableForProperty(x => x.SelectedUpdateChannelV3)
            .Subscribe(_ => UpdateChannelInfo());
        _distributionMetadataObserver ??= ViewModel.UpdateService
            .ObservableForProperty(x => x.DistributionMetadata)
            .Subscribe(_ => AlignSelectedUpdateChannel());
        _newVersionChangeLogObserver ??= ViewModel.UpdateService
            .WhenAnyPropertyChanged()
            .Subscribe(_ => UpdateNewVersionChangeLog());
        
    }


    private void Control_OnUnloaded(object? sender, RoutedEventArgs e)
    {
        _updateSettingsObserver?.Dispose();
        _updateSettingsObserver = null;
        _newVersionChangeLogObserver?.Dispose();
        _newVersionChangeLogObserver = null;
        _distributionMetadataObserver?.Dispose();
        _distributionMetadataObserver = null;
    }

    private void ButtonOpenDownloadTasks_OnClick(object? sender, RoutedEventArgs e)
    {
        OpenDrawer("DownloadInfoDrawer");
    }

    private async void ButtonCancelDownload_OnClick(object? sender, RoutedEventArgs e)
    {
        await ViewModel.UpdateService.StopDownloading();
    }

    private async void ButtonDeployUpdate_OnClick(object? sender, RoutedEventArgs e)
    {
        await ViewModel.UpdateService.ExtractUpdateAsync();
    }

    private void InfoBarError_OnCloseButtonClick(FAInfoBar sender, EventArgs args)
    {
        ViewModel.UpdateService.NetworkErrorException = null;
    }
    
    private void InfoBarDeployError_OnCloseButtonClick(FAInfoBar sender, EventArgs args)
    {
        ViewModel.UpdateService.DeployErrorException = null;
    }

    private void ButtonRestart_OnClick(object? sender, RoutedEventArgs e)
    {
        AppBase.Current.Restart(["-m"], true);
    }

    private async void SettingsExpanderItemCheckUpdateForce_OnClick(object? sender, RoutedEventArgs e)
    {
        await ViewModel.UpdateService.CheckUpdateAsync(true);
    }

    private async void ButtonShowChangeLogs_OnClick(object? sender, RoutedEventArgs e)
    {
        await OpenChangelogDrawerAsync();
    }

    private async void ChangelogPanel_OnRequestViewHistory(object? sender, EventArgs e)
    {
        await OpenChangelogDrawerAsync();
    }

    private async Task OpenChangelogDrawerAsync()
    {
        // 页面 Loaded 已预热索引（Control_OnLoaded），此处正文通常秒就绪；
        // 极端情况（冷启动直点）兜底骨架屏：先开抽屉再异步补正文。
        if (ViewModel.ChangelogPanelDocument == null)
        {
            ViewModel.ChangelogPanelDocument = ChangeLogDocument.Skeleton;
        }
        OpenDrawer("ChangeLogDrawer");
        if (ViewModel.ChangelogPanelDocument == ChangeLogDocument.Skeleton)
        {
            await EnsureChangelogIndexLoadedAsync();
        }
    }

    private string? _currentLoadedChangelogFile;

    /// <summary>
    /// 读 ChangeLogs 版本索引（首次），并预载最新版本正文。
    /// 各版本正文按需加载：打开面板只载当前版本，切版本再读对应文件。
    /// </summary>
    private async Task EnsureChangelogIndexLoadedAsync()
    {
        if (ViewModel.ChangelogVersions.Count > 0)
        {
            return;
        }

        var indexJson = await AssetLoader.ReadAllTextAsync(
            new Uri("avares://ClassIsland/Assets/Documents/ChangeLogs/index.json"));
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip
        };
        ViewModel.ChangelogVersions =
            JsonSerializer.Deserialize<ChangelogIndex>(indexJson, options)?.Entries ?? [];
        // 「当前版本」徽章：与运行时版本号一致的条目高亮（AppVersion=2.1.1.4 这类四段号直接对上）
        var runningVersion = AppBase.AppVersion;
        foreach (var entry in ViewModel.ChangelogVersions)
        {
            entry.IsCurrent = entry.Version == runningVersion;
        }
        await LoadChangelogVersionAsync(ViewModel.ChangelogVersions.FirstOrDefault()?.File ?? "");
    }

    private async void ChangelogPanel_OnVersionSelected(object? sender, string file)
    {
        if (file == _currentLoadedChangelogFile)
        {
            return;
        }

        await LoadChangelogVersionAsync(file);
    }

    private async Task LoadChangelogVersionAsync(string file)
    {
        if (string.IsNullOrWhiteSpace(file))
        {
            return;
        }

        try
        {
            var raw = await AssetLoader.ReadAllTextAsync(
                new Uri($"avares://ClassIsland/Assets/Documents/ChangeLogs/{file}"));
            var doc = ChangeLogParser.Parse(raw);
            // 正源 Markdown 不携带发布日期与发布者，从索引条目回填版本头展示所需字段
            var entry = ViewModel.ChangelogVersions.FirstOrDefault(v => v.File == file);
            if (entry != null)
            {
                doc.Tag = entry.Tag;
                doc.ReleaseTag = entry.Version;
                doc.Lead = doc.Lead.Length > 0 ? doc.Lead : entry.Lead;
                doc.Author = entry.Author;
                if (DateTime.TryParse(entry.Date, out var parsedDate))
                {
                    doc.Date = parsedDate;
                }
            }
            ViewModel.ChangelogPanelDocument = doc;
            _currentLoadedChangelogFile = file;
        }
        catch (Exception ex)
        {
            ViewModel.Logger.LogError(ex, "加载更新日志版本 {File} 失败", file);
        }
    }

    private void ChangelogPanel_OnRequestClose(object? sender, EventArgs e)
    {
        CloseDrawer();
    }

    /// <summary>
    /// 更新日志与插件 README 走同一条 Markdig 清洗管线：GitHub 通知块剥标记（[!caution]
    /// 一类原文会直接漏到渲染层）、裸 URL 链接化、徽章图抽离、空行归一。
    /// 抽屉与新版本 Tab 只渲染正文，抽走的横幅与徽章不在此展示。
    /// </summary>
    private static string CleanChangeLog(string raw)
    {
        return ClassIsland.Services.MarketReadmeProcessor.Process(raw, null, null).BodyMarkdown;
    }

    private async void MenuItemDownloadOnly_OnClick(object? sender, RoutedEventArgs e)
    {
        await ViewModel.UpdateService.DownloadUpdateAsync();
    }
}
