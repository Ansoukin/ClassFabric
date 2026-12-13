using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ClassIsland.Core.Controls.Automation;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Models.Automation.Triggers;
using ClassIsland.Shared.Enums;

namespace ClassIsland.Controls.TriggerSettingsControls;

/// <summary>
/// 特定时间点前：状态下拉（上课 / 课间休息 / 放学）+ “之前” + 时长输入 + 一句提示。
/// 设置字段 <c>TargetState</c>、<c>TimeSeconds</c>（秒）不变。
/// </summary>
public partial class PreTimePointTriggerSettingsControl : TriggerSettingsControlBase<PreTimePointTriggerSettings>
{
    private bool _loading;

    public PreTimePointTriggerSettingsControl()
    {
        InitializeComponent();
        DurationBox.Presets = [10, 30, 60, 300, 600];
        DurationBox.PropertyChanged += (_, e) =>
        {
            if (e.Property == DurationBox.ValueProperty) OnValueEdited();
        };
        Loaded += OnLoaded;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        _loading = true;
        StateComboBox.SelectedIndex = Settings.TargetState switch
        {
            TimeState.OnClass => 0,
            TimeState.Breaking => 1,
            TimeState.AfterSchool => 2,
            _ => -1,
        };
        DurationBox.Value = Settings.TimeSeconds;
        _loading = false;
        UpdateNote(Settings.TimeSeconds);
    }

    public void StateComboBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        Settings.TargetState = StateComboBox.SelectedIndex switch
        {
            0 => TimeState.OnClass,
            1 => TimeState.Breaking,
            2 => TimeState.AfterSchool,
            _ => Settings.TargetState,
        };
        UpdateNote(Settings.TimeSeconds);
    }

    private void OnValueEdited()
    {
        if (_loading) return;
        var v = DurationBox.Value;
        if (!double.IsNaN(v) && v >= 0)
        {
            Settings.TimeSeconds = v; // 无效输入不写回
        }

        UpdateNote(v);
    }

    private void UpdateNote(double v)
    {
        var state = StateComboBox.SelectedIndex switch { 0 => "上课", 1 => "课间休息", 2 => "放学", _ => "该时间点" };
        if (double.IsNaN(v)) Note.Set("请填写时长。", NoteLevel.Error);
        else if (v < 0) Note.Set("时长不能为负数。", NoteLevel.Error);
        else if (v == 0) Note.Set($"0 秒等于在{state}时触发。", NoteLevel.Warning);
        else if (v > 3600) Note.Set($"提前超过 1 小时，可能早于上一节{state}之前的时间点。", NoteLevel.Warning);
        else Note.Set($"在{state}前 {Describe(v)}触发。");
    }

    private static string Describe(double seconds) =>
        seconds >= 60 && seconds % 60 == 0 ? $"{seconds / 60:0} 分钟" : $"{seconds:0.##} 秒";
}
