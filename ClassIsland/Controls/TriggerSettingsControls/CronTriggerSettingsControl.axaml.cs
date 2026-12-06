using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;
using ClassIsland.Core.Controls;
using Avalonia.Data.Converters;
using Avalonia.Threading;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using ClassIsland.Core.Icons;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Models.Automation.Triggers;
using ClassIsland.ViewModels;

namespace ClassIsland.Controls.TriggerSettingsControls;

/// <summary>
/// 定时触发器设置面板。状态全部在 <see cref="CronEditorViewModel"/>；
/// Settings 要等控件进入可视树后才可用（创建控件时还是 null），在 OnAttachedToVisualTree 里接入。
/// </summary>
public partial class CronTriggerSettingsControl : TriggerSettingsControlBase<CronTriggerSettings>
{
    /// <summary>预览卡边框：首张用强调色，其余走主题默认。</summary>
    public static readonly FuncValueConverter<bool, IBrush> OccBorder =
        new(isFirst => isFirst ? new SolidColorBrush(Color.FromRgb(0x5B, 0x9D, 0xFF)) : null);

    public CronEditorViewModel ViewModel { get; } = new();

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };

    public CronTriggerSettingsControl()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => ViewModel.Tick();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ViewModel.Attach(Settings); // 这里 Settings 才可用

        // 把摘要按钮填进宿主行模板的头部槽位（与删除按钮、类型下拉同行）。
        // PART_HeaderHost 与本控件是兄弟节点，不在祖先链上，需从宿主 Grid 向下搜全树；
        // 找到槽位时隐藏控件内的兜底摘要，找不到则保持兜底显示。
        var hostGrid = this.GetVisualAncestors().OfType<Grid>()
            .FirstOrDefault(g => g.Children.OfType<ContentPresenter>()
                .Any(c => c.Name == "PART_HeaderHost"));
        if (hostGrid?.Children.OfType<ContentPresenter>()
            .FirstOrDefault(x => x.Name == "PART_HeaderHost") is { } headerHost)
        {
            headerHost.Content = BuildSummaryButton();
            ViewModel.HeaderFallbackVisible = false;
        }

        _timer.Start();
    }

    private Button? _summaryButton;

    /// <summary>构造摘要按钮（时钟图标 + 短句 + 展开箭头），状态随 VM 属性变化刷新。</summary>
    private Button BuildSummaryButton()
    {
        if (_summaryButton is not null)
            return _summaryButton;
        var icon = new IconText
        {
            Glyph = char.ConvertFromUtf32((int)FluentIconKind.ClockRegular),
            Foreground = new SolidColorBrush(Color.FromRgb(0x8F, 0xBC, 0xFF)),
        };
        var text = new TextBlock { Margin = new Thickness(6, 0, 0, 0) };
        var arrow = new IconText
        {
            Margin = new Thickness(6, 0, 0, 0),
            Opacity = 0.7,
            Glyph = char.ConvertFromUtf32((int)FluentIconKind.ChevronDownRegular),
        };
        var button = new Button
        {
            Theme = Application.Current?.Resources["TransparentButton"] as Avalonia.Styling.ControlTheme,
            HorizontalAlignment = HorizontalAlignment.Left,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { icon, text, arrow } },
        };
        button.Click += (_, _) => ViewModel.ToggleExpanded();
        ViewModel.PropertyChanged += (_, args) =>
        {
            // Raise() 用空字符串做全量通知，PropertyName 为 null/空时也要刷新。
            if (string.IsNullOrEmpty(args.PropertyName)
                || args.PropertyName is nameof(CronEditorViewModel.Summary) or nameof(CronEditorViewModel.IsExpanded))
            {
                text.Text = ViewModel.Summary;
                arrow.Glyph = char.ConvertFromUtf32((int)(ViewModel.IsExpanded
                    ? FluentIconKind.ChevronUpRegular
                    : FluentIconKind.ChevronDownRegular));
            }
        };
        text.Text = ViewModel.Summary;
        _summaryButton = button;
        return button;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _timer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private void Expand_OnClick(object? s, RoutedEventArgs e) => ViewModel.ToggleExpanded();

    private void Manual_OnClick(object? s, RoutedEventArgs e) => ViewModel.ToggleManual();

    private void Replace_OnClick(object? s, RoutedEventArgs e) => ViewModel.Replace();

    private void Keep_OnClick(object? s, RoutedEventArgs e) => ViewModel.Keep();

    private void Revert_OnClick(object? s, RoutedEventArgs e) => ViewModel.Revert();

    private void Undo_OnClick(object? s, RoutedEventArgs e) => ViewModel.Undo();

    private void Days_OnClick(object? s, RoutedEventArgs e) => ViewModel.QuickDays((string)((Button)s!).Tag!);

    private async void Copy_OnClick(object? s, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is { } c)
            await c.SetTextAsync(ViewModel.Expression);
    }
}
