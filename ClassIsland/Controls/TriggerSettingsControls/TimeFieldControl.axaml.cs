using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ClassIsland.Controls.TriggerSettingsControls;

/// <summary>
/// 时间字段：TimePicker（滚轮浮层）+ 常用时刻胶囊两种方式设置时刻。
/// </summary>
public partial class TimeFieldControl : UserControl
{
    public static readonly Avalonia.StyledProperty<TimeSpan?> TimeProperty =
        Avalonia.AvaloniaProperty.Register<TimeFieldControl, TimeSpan?>(nameof(Time),
            defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    /// <summary>当前时刻。null 按 08:00 处理。</summary>
    public TimeSpan? Time
    {
        get => GetValue(TimeProperty);
        set => SetValue(TimeProperty, value);
    }

    private bool _suppress;

    public TimeFieldControl()
    {
        InitializeComponent();
        SyncPresets();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TimeProperty)
            SyncPresets();
    }

    /// <summary>时刻变化时刷新胶囊选中态；非常用时刻时全部胶囊取消选中。</summary>
    private void SyncPresets()
    {
        if (_suppress)
            return;
        _suppress = true;
        var t = Time ?? new TimeSpan(8, 0, 0);
        var text = $"{t.Hours:00}:{t.Minutes:00}";
        PresetList.SelectedItem = PresetList.Items.OfType<ListBoxItem>()
            .FirstOrDefault(x => x.Content as string == text);
        _suppress = false;
    }

    private void PresetList_OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppress || PresetList.SelectedItem is not ListBoxItem { Content: string s })
            return;
        var parts = s.Split(':');
        if (parts.Length == 2 &&
            int.TryParse(parts[0], out var h) && int.TryParse(parts[1], out var m))
        {
            _suppress = true;
            Time = new TimeSpan(h, m, 0);
            _suppress = false;
            SyncPresets();
        }
    }
}
