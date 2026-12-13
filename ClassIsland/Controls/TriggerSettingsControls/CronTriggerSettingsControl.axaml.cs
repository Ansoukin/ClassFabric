using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Icons;
using ClassIsland.Models.Automation.Triggers;
using ClassIsland.ViewModels;

namespace ClassIsland.Controls.TriggerSettingsControls;

/// <summary>
/// 定时触发器设置面板，第四代自动化的第一个卡片编辑器样板。
/// 状态全部在 <see cref="CronEditorViewModel"/>；头部摘要、展开箭头、面板外框都由宿主
/// （<c>AutomationStepRow</c>）按 <see cref="TriggerEditorBase{T}.Card"/> 绘制，本控件只写内容。
/// </summary>
public partial class CronTriggerSettingsControl : TriggerEditorBase<CronTriggerSettings>
{
    public CronEditorViewModel ViewModel { get; } = new();

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _attached;

    public CronTriggerSettingsControl()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => ViewModel.Tick();
        ViewModel.PropertyChanged += (_, _) => SyncCard();
        Card.PropertyChanged += (_, e) =>
        {
            // 宿主点击头部会写 Card.IsExpanded；VM 的展开状态跟随。
            if (_attached && e.PropertyName == nameof(CardState.IsExpanded))
                ViewModel.SetExpanded(Card.IsExpanded);
        };
    }

    /// <summary>Settings 此时才可用（构造函数里还是 null）。</summary>
    protected override void OnSettingsAttached()
    {
        ViewModel.Attach(Settings);
        Card.Glyph = char.ConvertFromUtf32((int)FluentIconKind.ClockRegular);
        _attached = true;
        SyncCard();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _timer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>把 VM 状态同步给宿主读取的 <see cref="CardState"/>。</summary>
    private void SyncCard()
    {
        if (!_attached) return;
        Card.Summary = ViewModel.Summary;
        Card.IsInvalid = ViewModel.HasInvalidHeadline;
        Card.IsExpanded = ViewModel.IsExpanded;
        Echo.Set(ViewModel.Headline, ViewModel.HasNextText ? ViewModel.NextText : null);
    }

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
