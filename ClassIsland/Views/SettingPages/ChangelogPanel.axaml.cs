using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Icons;
using ClassIsland.Services;
using ClassIsland.Services.AppUpdating.Sources;
using ClassIsland.Shared;
using ClassIsland.Models.Update;
using FluentAvalonia.UI.Controls;

namespace ClassIsland.Views.SettingPages;

/// <summary>
/// 结构化更新日志面板。数据由宿主（更新设置页）加载：打开时读 ChangeLogs 索引选定版本正文，
/// 解析成 ChangeLogDocument 后赋给 Document；版本切换通过 VersionSelected 事件回宿主按需加载。
/// 版本导航只保留左侧列表；抽屉宽度随宿主窗口宽度按比例伸缩。
/// </summary>
public partial class ChangelogPanel : UserControl
{
    public static readonly StyledProperty<ChangeLogDocument?> DocumentProperty =
        AvaloniaProperty.Register<ChangelogPanel, ChangeLogDocument?>(nameof(Document));

    public static readonly StyledProperty<IList<ChangelogVersionInfo>?> VersionsProperty =
        AvaloniaProperty.Register<ChangelogPanel, IList<ChangelogVersionInfo>?>(nameof(Versions));

    /// <summary>
    /// 内联文档模式：隐藏抽屉顶栏与左侧版本栏，去除固定抽屉宽度与嵌套滚动，
    /// 供更新页「更新日志」标签直接嵌入渲染远端新版本发布说明。
    /// </summary>
    public static readonly StyledProperty<bool> IsInlineModeProperty =
        AvaloniaProperty.Register<ChangelogPanel, bool>(nameof(IsInlineMode));

    public ChangeLogDocument? Document
    {
        get => GetValue(DocumentProperty);
        set => SetValue(DocumentProperty, value);
    }

    public IList<ChangelogVersionInfo>? Versions
    {
        get => GetValue(VersionsProperty);
        set => SetValue(VersionsProperty, value);
    }

    public bool IsInlineMode
    {
        get => GetValue(IsInlineModeProperty);
        set => SetValue(IsInlineModeProperty, value);
    }

    /// <summary>宿主接线关闭按钮（抽屉收起）。</summary>
    public event EventHandler? RequestClose;

    /// <summary>版本列表选中变化，参数为该版本资产文件名。</summary>
    public event EventHandler<string>? VersionSelected;

    /// <summary>内联模式下点击页脚「查看更新日志」按钮，通知宿主打开完整历史日志抽屉。</summary>
    public event EventHandler? RequestViewHistory;

    private Window? _rootWindow;

    public ChangelogPanel()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsInlineModeProperty && HeaderBorder != null)
        {
            ApplyLayoutMode();
        }
        else if (change.Property == VersionsProperty && !IsInlineMode && VersionRail != null
                 && VersionRail.SelectedItem == null && Versions is { Count: > 0 })
        {
            VersionRail.SelectedIndex = 0;
        }
    }

    private void ApplyLayoutMode()
    {
        var inline = IsInlineMode;
        HeaderBorder.IsVisible = !inline;
        VersionRail.IsVisible = !inline;
        DocTitleHeader.IsVisible = !inline;
        ButtonViewHistory.IsVisible = inline;
        if (inline)
        {
            RootBorder.Width = double.NaN;
            RootBorder.Background = Brushes.Transparent;
            RootBorder.BorderThickness = new Thickness(0);
            ContentScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            DocumentStack.Margin = new Thickness(0, 10, 0, 16);
        }
        else
        {
            RootBorder.ClearValue(Border.BackgroundProperty);
            RootBorder.BorderThickness = new Thickness(1, 0, 0, 0);
            ContentScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            DocumentStack.Margin = new Thickness(24, 16, 26, 20);
        }
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        ApplyLayoutMode();
        if (!IsInlineMode)
        {
            AttachRootWindow();

            // 默认选中最新版本：宿主据 SelectionChanged 加载对应正文
            if (VersionRail.SelectedItem == null && Versions is { Count: > 0 })
            {
                VersionRail.SelectedIndex = 0;
            }
        }
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        if (_rootWindow != null)
        {
            _rootWindow.SizeChanged -= OnRootWindowSizeChanged;
            _rootWindow = null;
        }
    }

    private void AttachRootWindow()
    {
        _rootWindow = this.VisualRoot as Window;
        if (_rootWindow == null)
        {
            return;
        }

        _rootWindow.SizeChanged += OnRootWindowSizeChanged;
        UpdateResponsiveState(_rootWindow.Bounds.Width);
    }

    private void OnRootWindowSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        UpdateResponsiveState(e.NewSize.Width);
    }

    // 抽屉宽度 = clamp(480, 宿主宽×0.55, 720)。版本导航只有左侧列表一态；
    // 顶部胶囊条已按指令删除（多套导航同显的互斥问题随之消失）。
    private void UpdateResponsiveState(double hostWidth)
    {
        if (IsInlineMode)
        {
            return;
        }

        var width = Math.Clamp(hostWidth * 0.55, 480, 720);
        RootBorder.Width = Math.Round(width);
    }

    private void ButtonClose_OnClick(object? sender, RoutedEventArgs e)
    {
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    private void ButtonGitHub_OnClick(object? sender, RoutedEventArgs e)
    {
        var sourceId = IAppHost.TryGetService<SettingsService>()?.Settings.UpdateSourceId;
        var baseUrl = string.Equals(sourceId, UpdateSourceIds.GitCode, StringComparison.OrdinalIgnoreCase)
            ? "https://gitcode.com/Ansoukin/ClassFabric/releases"
            : "https://github.com/Ansoukin/ClassFabric/releases";
        var releaseTag = Document?.ReleaseTag;
        var targetUrl = !string.IsNullOrWhiteSpace(releaseTag)
            ? $"{baseUrl}/tag/{Uri.EscapeDataString(releaseTag.Trim())}"
            : baseUrl;
        IAppHost.TryGetService<IUriNavigationService>()?.NavigateWrapped(new Uri(targetUrl));
    }

    private void ButtonViewHistory_OnClick(object? sender, RoutedEventArgs e)
    {
        RequestViewHistory?.Invoke(this, EventArgs.Empty);
    }

    private void ButtonLink_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string url } && !string.IsNullOrWhiteSpace(url))
        {
            IAppHost.TryGetService<IUriNavigationService>()?.NavigateWrapped(new Uri(url));
        }
    }

    private void VersionList_OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox { SelectedItem: ChangelogVersionInfo info })
        {
            VersionSelected?.Invoke(this, info.File);
        }
    }

    /// <summary>宿主在加载完成后调用，将版本列表选中定位到指定文件（默认最新版本）。</summary>
    public void SelectVersion(string file)
    {
        if (Versions == null)
        {
            return;
        }

        foreach (var (index, info) in Versions.Index())
        {
            if (info.File == file)
            {
                VersionRail.SelectedIndex = index;
                return;
            }
        }
    }

    public static readonly FuncValueConverter<ChangeLogNoticeKind, FAInfoBarSeverity> NoticeKindToSeverityConverter =
        new(kind => kind switch
        {
            ChangeLogNoticeKind.Warning => FAInfoBarSeverity.Warning,
            ChangeLogNoticeKind.Important => FAInfoBarSeverity.Warning,
            ChangeLogNoticeKind.Caution => FAInfoBarSeverity.Error,
            _ => FAInfoBarSeverity.Informational
        });

    public static readonly FuncValueConverter<ChangeLogItemKind, string> ItemKindToGlyphConverter =
        new(kind => kind switch
        {
            ChangeLogItemKind.New => FluentIcons.AddCircleRegular,
            ChangeLogItemKind.Optimization => FluentIcons.SparkleRegular,
            ChangeLogItemKind.Fix => FluentIcons.WrenchRegular,
            _ => FluentIcons.ArrowSwapRegular
        });

    // 分节标题图标：按正源节标题语义映射到 Fluent System Icons。
    public static readonly FuncValueConverter<string, string> SectionGlyphConverter =
        new(title =>
        {
            if (string.IsNullOrEmpty(title))
            {
                return FluentIcons.TextBulletListRegular;
            }
            if (title.Contains('新') || title.Contains('增'))
            {
                return FluentIcons.RocketRegular;
            }
            if (title.Contains('修') || title.Contains("Bug") || title.Contains("bug"))
            {
                return FluentIcons.BugRegular;
            }
            return FluentIcons.ArrowSwapRegular;
        });

    public static readonly FuncValueConverter<bool, FontWeight> IsHeaderToFontWeightConverter =
        new(_ => FontWeight.Normal);

    public static readonly FuncValueConverter<bool, Thickness> IsHeaderToMarginConverter =
        new(_ => new Thickness(0));
}
