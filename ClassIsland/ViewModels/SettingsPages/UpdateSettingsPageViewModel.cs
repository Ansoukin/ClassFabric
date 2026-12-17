using System.Collections.Generic;
using ClassIsland.Models.Update;
using ClassIsland.Services;
using ClassIsland.Services.AppUpdating;
using ClassIsland.Services.AppUpdating.Sources;
using ClassIsland.Views;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using PhainonDistributionCenter.Shared.Models.Client;
using UpdateSettingsPage = ClassIsland.Views.SettingPages.UpdateSettingsPage;

namespace ClassIsland.ViewModels.SettingsPages;

public partial class UpdateSettingsPageViewModel(ILogger<UpdateSettingsPage> logger, UpdateService updateService, SettingsService settingsService) : ObservableObject
{
    public ILogger<UpdateSettingsPage> Logger { get; } = logger;
    public UpdateService UpdateService { get; } = updateService;
    public SettingsService SettingsService { get; } = settingsService;

    [ObservableProperty] private DistributionMetadata.DistributionChannel _selectedChannel = new();

    /// <summary>
    /// 更新源是否为 ClassIsland 分发中心。分发中心会把应用更新成官方 ClassIsland，
    /// 需要在设置页展示切换警告，且通道清单走分发中心自己的数据。
    /// </summary>
    public bool IsDistributionCenterSelected =>
        UpdateSourceIds.FromIndex(SelectedUpdateSourceIndex) == UpdateSourceIds.PhainonDistributionCenter;

    /// <summary>
    /// 设置界面中选中的更新源索引，与 <c>Settings.UpdateSourceId</c> 双向同步。
    /// </summary>
    public int SelectedUpdateSourceIndex
    {
        get => UpdateSourceIds.GetIndex(SettingsService.Settings.UpdateSourceId);
        set
        {
            var sourceId = UpdateSourceIds.FromIndex(value);
            if (SettingsService.Settings.UpdateSourceId == sourceId)
            {
                return;
            }

            SettingsService.Settings.UpdateSourceId = sourceId;
            UpdateService.RefreshLocalChannelMetadata();
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsDistributionCenterSelected));
        }
    }

    [ObservableProperty] private string _newVersionChangeLogDocument = "";

    /// <summary>检测到新版本时的结构化更新日志（可解析标准格式时走原生渲染，否则回退 Markdown）。</summary>
    [ObservableProperty] private ChangeLogDocument? _newVersionChangelogPanelDocument;

    /// <summary>结构化更新日志面板的当前版本文档（ChangelogParser 产物）。</summary>
    [ObservableProperty] private ChangeLogDocument? _changelogPanelDocument;

    /// <summary>面板版本列表（ChangeLogs/index.json 反序列化，按新到旧排序）。</summary>
    [ObservableProperty] private List<ChangelogVersionInfo> _changelogVersions = [];
}
