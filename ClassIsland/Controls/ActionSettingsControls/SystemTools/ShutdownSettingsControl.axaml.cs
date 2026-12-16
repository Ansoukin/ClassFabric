using System;
using Avalonia.Interactivity;
using ClassIsland.Assets.Localization.Controls.AutomationActions;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Controls.Automation;
using ClassIsland.Core.Icons;
using ClassIsland.Models.Actions.SystemTools;

namespace ClassIsland.Controls.ActionSettingsControls.SystemTools;

/// <summary>
/// 计时关机行动的第四代卡片设置界面。
/// 设置字段 <c>Seconds</c>、<c>ShowPrompt</c>、<c>NotifyOnExecute</c> 保持不变。
/// </summary>
public partial class ShutdownSettingsControl : ActionEditorBase<ShutdownSettings>
{
    private const int MaxShutdownSeconds = 86400;

    private bool _loading;

    public ShutdownSettingsControl()
    {
        InitializeComponent();
        CountdownInput.Units = [DurationUnit.Seconds, DurationUnit.Minutes, DurationUnit.Hours];
        CountdownInput.Presets = [0, 30, 60, 300, 600, 1800];
        CountdownInput.PropertyChanged += (_, e) =>
        {
            if (e.Property == DurationBox.ValueProperty) OnEdited();
        };
        ShowPromptCheck.IsCheckedChanged += (_, _) => OnEdited();
        NotifyCheck.IsCheckedChanged += (_, _) => OnEdited();
    }

    protected override void OnSettingsAttached()
    {
        Card.Glyph = FluentIcons.PowerRegular;
        _loading = true;
        CountdownInput.Value = Settings.Seconds;
        ShowPromptCheck.IsChecked = Settings.ShowPrompt;
        NotifyCheck.IsChecked = Settings.NotifyOnExecute;
        _loading = false;
        RefreshView(Settings.Seconds, writeBack: false);
    }

    private void OnEdited()
    {
        if (_loading) return;
        RefreshView(CountdownInput.Value, writeBack: true);
    }

    private void RefreshView(double secondsValue, bool writeBack)
    {
        var showPrompt = ShowPromptCheck.IsChecked ?? true;
        var notify = NotifyCheck.IsChecked ?? false;

        if (writeBack)
        {
            Settings.ShowPrompt = showPrompt;
            Settings.NotifyOnExecute = notify;
        }

        string? error = null;
        if (double.IsNaN(secondsValue))
            error = Localization.ShutdownErrEmpty;
        else if (secondsValue < 0 || secondsValue > MaxShutdownSeconds)
            error = Localization.ShutdownErrRange;
        else if (Math.Abs(secondsValue - Math.Round(secondsValue)) > 1e-9)
            error = Localization.ShutdownErrWholeSec;

        if (error != null)
        {
            // 无效输入不写回 Settings.Seconds，保留上一次有效值。
            Card.Summary = Localization.AdvShutdownSummaryInvalid;
            Card.IsInvalid = true;
            Echo.Set(error, string.Format(Localization.DraftUnsavedFallbackFmt, FormatDuration(Settings.Seconds)), NoteLevel.Error);
            DangerNotice.IsVisible = false;
            Note.Set(null);
            CommandPreview.Text = $"shutdown -s -t {Settings.Seconds}";
            return;
        }

        var seconds = (int)Math.Round(secondsValue);
        if (writeBack) Settings.Seconds = seconds;

        var headline = seconds == 0 ? Localization.ShutdownImmediateLabel : string.Format(Localization.ShutdownInFmt, FormatDuration(seconds));
        var promptDetail = showPrompt
            ? Localization.ShutdownPromptDetail
            : Localization.ShutdownSilentDetail;
        var notifyDetail = notify ? Localization.ShutdownNotifyAppend : "";

        Card.Summary = showPrompt ? headline : string.Format(Localization.ShutdownSilentSummaryFmt, headline);
        Card.IsInvalid = false;
        Echo.Set(headline, promptDetail + notifyDetail);
        CommandPreview.Text = $"shutdown -s -t {seconds}";

        var isImmediateSilent = seconds == 0 && !showPrompt;
        DangerNotice.IsVisible = isImmediateSilent;

        if (!OperatingSystem.IsWindows())
        {
            Note.Set(Localization.ShutdownNonWinWarn, NoteLevel.Warning);
        }
        else if (isImmediateSilent)
        {
            Note.Set(null);
        }
        else if (seconds == 0)
        {
            Note.Set(Localization.ShutdownZeroPromptWarn, NoteLevel.Warning);
        }
        else if (!showPrompt)
        {
            Note.Set(Localization.ShutdownSkipPromptEnterWarn, NoteLevel.Warning);
        }
        else if (seconds < 30)
        {
            Note.Set(Localization.ShutdownShortWarn, NoteLevel.Warning);
        }
        else
        {
            Note.Set(null);
        }
    }

    private void SafePresetButton_OnClick(object? sender, RoutedEventArgs e)
    {
        _loading = true;
        CountdownInput.Value = 60;
        ShowPromptCheck.IsChecked = true;
        _loading = false;
        RefreshView(60, writeBack: true);
    }

    private static string FormatDuration(int totalSeconds)
    {
        if (totalSeconds <= 0) return Localization.DurationZeroSeconds;
        var hours = totalSeconds / 3600;
        var minutes = totalSeconds % 3600 / 60;
        var seconds = totalSeconds % 60;

        if (hours > 0 && minutes == 0 && seconds == 0) return string.Format(Localization.DurationHoursFmt, hours);
        if (hours > 0 && seconds == 0) return string.Format(Localization.DurationHoursMinutesFmt, hours, minutes);
        if (hours > 0) return string.Format(Localization.DurationHoursMinSecFmt, hours, minutes, seconds);
        if (minutes > 0 && seconds == 0) return string.Format(Localization.DurationMinutesFmt, minutes);
        if (minutes > 0) return string.Format(Localization.DurationMinSecFmt, minutes, seconds);
        return string.Format(Localization.DurationSecondsFmt, seconds);
    }
}
