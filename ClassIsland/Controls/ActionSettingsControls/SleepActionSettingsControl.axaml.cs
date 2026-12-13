using System;
using Avalonia.Interactivity;
using ClassIsland.Core.Controls.Automation;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Models.Actions;

namespace ClassIsland.Controls.ActionSettingsControls;

/// <summary>
/// 等待时长：时长输入（秒 / 分钟）+ 常用值 + 一句提示。设置字段 <c>Value</c>（秒）不变。
/// </summary>
public partial class SleepActionSettingsControl : ActionSettingsControlBase<SleepActionSettings>
{
    public SleepActionSettingsControl()
    {
        InitializeComponent();
        DurationInput.Presets = [1, 5, 30, 60, 300];
        DurationInput.PropertyChanged += (_, e) =>
        {
            if (e.Property == DurationBox.ValueProperty) OnValueEdited();
        };
        Loaded += OnLoaded;
    }

    private bool _loading;

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        // 此时 Settings 已由宿主附加
        _loading = true;
        DurationInput.Value = Settings.Value;
        _loading = false;
        UpdateNote(Settings.Value);
    }

    private void OnValueEdited()
    {
        if (_loading) return;
        var v = DurationInput.Value;
        if (!double.IsNaN(v) && v >= 0)
        {
            Settings.Value = v; // 无效输入（空 / 负数）不写回，保留上一次有效值
        }

        UpdateNote(v);
    }

    private void UpdateNote(double v)
    {
        if (double.IsNaN(v)) NoteLine.Set("请填写等待时长。", NoteLevel.Error);
        else if (v < 0) NoteLine.Set("时长不能为负数。", NoteLevel.Error);
        else if (v == 0) NoteLine.Set("等待 0 秒等于没有等待，可以直接删掉这一步。", NoteLevel.Warning);
        else if (v > 600) NoteLine.Set("等待超过 10 分钟，期间这个自动化会一直处于运行中。", NoteLevel.Warning);
        else NoteLine.Set($"等待 {Describe(v)}后继续执行下一步。");
    }

    private static string Describe(double seconds) =>
        seconds >= 60 && seconds % 60 == 0 ? $"{seconds / 60:0} 分钟" : $"{seconds:0.##} 秒";
}
