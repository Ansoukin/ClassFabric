using System;
using Avalonia.Interactivity;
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
            error = "请填写关机倒计时";
        else if (secondsValue < 0 || secondsValue > MaxShutdownSeconds)
            error = "倒计时需在 0 秒至 24 小时（86400 秒）之间";
        else if (Math.Abs(secondsValue - Math.Round(secondsValue)) > 1e-9)
            error = "关机倒计时必须为整秒";

        if (error != null)
        {
            // 无效输入不写回 Settings.Seconds，保留上一次有效值。
            Card.Summary = "关机倒计时无效";
            Card.IsInvalid = true;
            Echo.Set(error, $"当前草稿未保存，仍按上次有效值（{FormatDuration(Settings.Seconds)}）执行", NoteLevel.Error);
            DangerNotice.IsVisible = false;
            Note.Set(null);
            CommandPreview.Text = $"shutdown -s -t {Settings.Seconds}";
            return;
        }

        var seconds = (int)Math.Round(secondsValue);
        if (writeBack) Settings.Seconds = seconds;

        var headline = seconds == 0 ? "立即关机" : $"{FormatDuration(seconds)}后关机";
        var promptDetail = showPrompt
            ? "执行前弹出系统倒计时提示"
            : "自动确认跳过系统关机提示";
        var notifyDetail = notify ? "，同时发送应用内提醒" : "";

        Card.Summary = showPrompt ? headline : $"{headline}（无提示）";
        Card.IsInvalid = false;
        Echo.Set(headline, promptDetail + notifyDetail);
        CommandPreview.Text = $"shutdown -s -t {seconds}";

        var isImmediateSilent = seconds == 0 && !showPrompt;
        DangerNotice.IsVisible = isImmediateSilent;

        if (!OperatingSystem.IsWindows())
        {
            Note.Set("此行动调用 Windows 的 shutdown 命令，在当前操作系统上会自动跳过。", NoteLevel.Warning);
        }
        else if (isImmediateSilent)
        {
            Note.Set(null);
        }
        else if (seconds == 0)
        {
            Note.Set("倒计时为 0 秒会立即触发关机流程，请确认执行时机。", NoteLevel.Warning);
        }
        else if (!showPrompt)
        {
            Note.Set("跳过系统提示时会在命令执行后模拟一次回车，请避免同时弹出其他确认框。", NoteLevel.Warning);
        }
        else if (seconds < 30)
        {
            Note.Set("倒计时较短，建议至少预留 30 秒以上以便师生保存文件。", NoteLevel.Warning);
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
        if (totalSeconds <= 0) return "0 秒";
        var hours = totalSeconds / 3600;
        var minutes = totalSeconds % 3600 / 60;
        var seconds = totalSeconds % 60;

        if (hours > 0 && minutes == 0 && seconds == 0) return $"{hours} 小时";
        if (hours > 0 && seconds == 0) return $"{hours} 小时 {minutes} 分钟";
        if (hours > 0) return $"{hours} 小时 {minutes} 分 {seconds} 秒";
        if (minutes > 0 && seconds == 0) return $"{minutes} 分钟";
        if (minutes > 0) return $"{minutes} 分 {seconds} 秒";
        return $"{seconds} 秒";
    }
}
