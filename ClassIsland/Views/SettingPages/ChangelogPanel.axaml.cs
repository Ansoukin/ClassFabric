using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Services;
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

    /// <summary>宿主接线关闭按钮（抽屉收起）。</summary>
    public event EventHandler? RequestClose;

    /// <summary>版本列表选中变化，参数为该版本资产文件名。</summary>
    public event EventHandler<string>? VersionSelected;

    private Window? _rootWindow;

    public ChangelogPanel()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        AttachRootWindow();

        // 默认选中最新版本：宿主据 SelectionChanged 加载对应正文
        if (VersionRail.SelectedItem == null && Versions is { Count: > 0 })
        {
            VersionRail.SelectedIndex = 0;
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
        var width = Math.Clamp(hostWidth * 0.55, 480, 720);
        RootBorder.Width = Math.Round(width);
    }

    private void ButtonClose_OnClick(object? sender, RoutedEventArgs e)
    {
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    private void ButtonGitHub_OnClick(object? sender, RoutedEventArgs e)
    {
        IAppHost.TryGetService<IUriNavigationService>()?.NavigateWrapped(new Uri("https://github.com/Ansoukin/ClassFabric/releases"));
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
            ChangeLogNoticeKind.Important => FAInfoBarSeverity.Informational,
            ChangeLogNoticeKind.Caution => FAInfoBarSeverity.Error,
            _ => FAInfoBarSeverity.Informational
        });

    // FluentIcon.Glyph 继承自 FAFontIcon，类型为 string（UTF-32 码点转字符）。
    // 码点取自 FluentSystemIcons-Resizable.json（ic_fluent_*_20_regular 实测值）。
    public static readonly FuncValueConverter<ChangeLogItemKind, string> ItemKindToGlyphConverter =
        new(kind => kind switch
        {
            ChangeLogItemKind.New => char.ConvertFromUtf32(0xE00F),        // add_circle
            ChangeLogItemKind.Optimization => char.ConvertFromUtf32(0xEFFF), // sparkle
            ChangeLogItemKind.Fix => char.ConvertFromUtf32(0xF4C1),        // wrench
            _ => char.ConvertFromUtf32(0xE15F)                             // arrow_swap
        });

    public static readonly FuncValueConverter<ChangeLogItemKind, IBrush> ItemKindToBrushConverter =
        new(kind => kind switch
        {
            ChangeLogItemKind.New => new SolidColorBrush(Color.Parse("#6CCB5F")),
            ChangeLogItemKind.Fix => new SolidColorBrush(Color.Parse("#FF99A4")),
            ChangeLogItemKind.Optimization => new SolidColorBrush(Color.Parse("#60AFEF")),
            _ => new SolidColorBrush(Color.Parse("#9B9B9B"))
        });

    // 分节标题图标：按正源节标题语义映射到 Fluent System Icons（火箭/虫/清理）。
    public static readonly FuncValueConverter<string, string> SectionGlyphConverter =
        new(title =>
        {
            if (string.IsNullOrEmpty(title))
            {
                return char.ConvertFromUtf32(0xF200); // text_bullet_list 兜底
            }
            if (title.Contains('新') || title.Contains('增'))
            {
                return char.ConvertFromUtf32(0xEEA1); // rocket
            }
            if (title.Contains('修') || title.Contains("Bug") || title.Contains("bug"))
            {
                return char.ConvertFromUtf32(0xE2C8); // bug
            }
            return char.ConvertFromUtf32(0xE15F);     // arrow_swap（其它变更）
        });

    public static readonly FuncValueConverter<bool, FontWeight> IsHeaderToFontWeightConverter =
        new(_ => FontWeight.Normal);

    public static readonly FuncValueConverter<bool, Thickness> IsHeaderToMarginConverter =
        new(_ => new Thickness(0));
}
