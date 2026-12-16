using System;
using ClassIsland.Assets.Localization.Controls.AutomationActions;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Controls.Automation;
using ClassIsland.Core.Icons;
using ClassIsland.Models.Actions.SystemTools;

namespace ClassIsland.Controls.ActionSettingsControls.SystemTools;

/// <summary>
/// 高级计时关机行动的第四代卡片设置界面。
/// 保留原有 <c>Minutes</c> 字段并新增 <c>AutoShutdownOnNoResponse</c> 选项。
/// </summary>
public partial class AdvancedShutdownSettingsControl : ActionEditorBase<AdvancedShutdownSettings>
{
    private const int MinShutdownMinutes = 1;
    private const int MaxShutdownMinutes = 1440;

    private bool _loading;

    public AdvancedShutdownSettingsControl()
    {
        InitializeComponent();
        CountdownInput.Units = [DurationUnit.Minutes, DurationUnit.Hours];
        CountdownInput.Presets = [1, 2, 5, 10, 30, 60];
        CountdownInput.PropertyChanged += (_, e) =>
        {
            if (e.Property == DurationBox.ValueProperty) OnEdited();
        };
        AutoShutdownCheck.IsCheckedChanged += (_, _) => OnEdited();
    }

    protected override void OnSettingsAttached()
    {
        Card.Glyph = FluentIcons.ClockSparkleRegular;
        _loading = true;
        CountdownInput.Value = Settings.Minutes;
        AutoShutdownCheck.IsChecked = Settings.AutoShutdownOnNoResponse;
        _loading = false;
        RefreshView(Settings.Minutes, writeBack: false);
    }

    private void OnEdited()
    {
        if (_loading) return;
        RefreshView(CountdownInput.Value, writeBack: true);
    }

    private void RefreshView(double minutesValue, bool writeBack)
    {
        var autoShutdown = AutoShutdownCheck.IsChecked ?? false;

        if (writeBack)
        {
            Settings.AutoShutdownOnNoResponse = autoShutdown;
        }

        string? error = null;
        if (double.IsNaN(minutesValue))
            error = Localization.AdvShutdownErrEmpty;
        else if (minutesValue < MinShutdownMinutes || minutesValue > MaxShutdownMinutes)
            error = Localization.AdvShutdownErrRange;
        else if (Math.Abs(minutesValue - Math.Round(minutesValue)) > 1e-9)
            error = Localization.AdvShutdownErrWholeMin;

        if (error != null)
        {
            // 无效输入不写回 Settings.Minutes，保留上一次有效值。
            Card.Summary = Localization.AdvShutdownSummaryInvalid;
            Card.IsInvalid = true;
            Echo.Set(error, string.Format(Localization.DraftUnsavedFallbackFmt, FormatDuration(Math.Max(MinShutdownMinutes, Settings.Minutes))), NoteLevel.Error);
            Note.Set(null);
            return;
        }

        var minutes = (int)Math.Round(minutesValue);
        if (writeBack) Settings.Minutes = minutes;

        var durationText = FormatDuration(minutes);
        Card.IsInvalid = false;

        if (autoShutdown)
        {
            Card.Summary = string.Format(Localization.AdvShutdownAutoSummaryFmt, durationText);
            Echo.Set(string.Format(Localization.AdvShutdownAutoSummaryFmt, durationText), Localization.AdvShutdownAutoEchoDesc);
        }
        else
        {
            Card.Summary = string.Format(Localization.AdvShutdownManualSummaryFmt, durationText);
            Echo.Set(string.Format(Localization.AdvShutdownManualEchoTitleFmt, durationText), Localization.AdvShutdownManualEchoDesc);
        }

        if (!OperatingSystem.IsWindows())
        {
            Note.Set(Localization.AdvShutdownNonWinWarn, NoteLevel.Warning);
        }
        else if (autoShutdown && minutes == 1)
        {
            Note.Set(Localization.AdvShutdownShortAutoWarn, NoteLevel.Warning);
        }
        else
        {
            Note.Set(null);
        }
    }

    private static string FormatDuration(int totalMinutes)
    {
        if (totalMinutes <= 0) return Localization.DurationZeroMinutes;
        var hours = totalMinutes / 60;
        var minutes = totalMinutes % 60;

        if (hours > 0 && minutes == 0) return string.Format(Localization.DurationHoursFmt, hours);
        if (hours > 0) return string.Format(Localization.DurationHoursMinutesFmt, hours, minutes);
        return string.Format(Localization.DurationMinutesFmt, minutes);
    }
}
