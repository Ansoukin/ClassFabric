using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ClassIsland.Assets.Localization.Controls.AutomationTriggers;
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
        var state = StateComboBox.SelectedIndex switch
        {
            0 => Localization.TimeStateOnClass,
            1 => Localization.TimeStateBreaking,
            2 => Localization.TimeStateAfterSchool,
            _ => Localization.PreTimePointFallbackTarget
        };
        if (double.IsNaN(v)) Note.Set(Localization.PreTimePointErrEmpty, NoteLevel.Error);
        else if (v < 0) Note.Set(Localization.PreTimePointErrNegative, NoteLevel.Error);
        else if (v == 0) Note.Set(string.Format(Localization.PreTimePointWarnZeroFmt, state), NoteLevel.Warning);
        else if (v > 3600) Note.Set(string.Format(Localization.PreTimePointWarnOverHourFmt, state), NoteLevel.Warning);
        else Note.Set(string.Format(Localization.PreTimePointNoteFmt, state, Describe(v)));
    }

    private static string Describe(double seconds) =>
        seconds >= 60 && seconds % 60 == 0
            ? string.Format(Localization.PreTimePointDescMinFmt, seconds / 60)
            : string.Format(Localization.PreTimePointDescSecFmt, seconds);
}
