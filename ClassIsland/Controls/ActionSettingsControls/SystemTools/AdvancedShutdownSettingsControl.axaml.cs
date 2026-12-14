using System;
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
            error = "请填写初始倒计时";
        else if (minutesValue < MinShutdownMinutes || minutesValue > MaxShutdownMinutes)
            error = "倒计时需在 1 分钟至 24 小时（1440 分钟）之间";
        else if (Math.Abs(minutesValue - Math.Round(minutesValue)) > 1e-9)
            error = "初始倒计时必须为整分钟";

        if (error != null)
        {
            // 无效输入不写回 Settings.Minutes，保留上一次有效值。
            Card.Summary = "关机倒计时无效";
            Card.IsInvalid = true;
            Echo.Set(error, $"当前草稿未保存，仍按上次有效值（{FormatDuration(Math.Max(MinShutdownMinutes, Settings.Minutes))}）执行", NoteLevel.Error);
            Note.Set(null);
            return;
        }

        var minutes = (int)Math.Round(minutesValue);
        if (writeBack) Settings.Minutes = minutes;

        var durationText = FormatDuration(minutes);
        Card.IsInvalid = false;

        if (autoShutdown)
        {
            Card.Summary = $"{durationText}后自动关机";
            Echo.Set($"{durationText}后自动关机", "弹出可交互倒计时窗口，倒计时结束且无操作时将自动执行关机");
        }
        else
        {
            Card.Summary = $"{durationText}倒计时（无操作不关机）";
            Echo.Set($"倒计时 {durationText}，无人操作时不关机", "弹出倒计时窗口，仅在点击“已阅”“延迟”或“立即关机”后执行关机");
        }

        if (!OperatingSystem.IsWindows())
        {
            Note.Set("此行动依赖 Windows 的关机命令，在当前操作系统上会自动跳过。", NoteLevel.Warning);
        }
        else if (autoShutdown && minutes == 1)
        {
            Note.Set("已启用无人操作自动关机且倒计时仅 1 分钟，建议适当延长以便师生保存文件。", NoteLevel.Warning);
        }
        else
        {
            Note.Set(null);
        }
    }

    private static string FormatDuration(int totalMinutes)
    {
        if (totalMinutes <= 0) return "0 分钟";
        var hours = totalMinutes / 60;
        var minutes = totalMinutes % 60;

        if (hours > 0 && minutes == 0) return $"{hours} 小时";
        if (hours > 0) return $"{hours} 小时 {minutes} 分钟";
        return $"{minutes} 分钟";
    }
}
