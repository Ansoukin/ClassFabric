using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Avalonia.Controls;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Controls.Automation;
using ClassIsland.Core.Icons;
using ClassIsland.Models.Actions;
using ClassIsland.Services.Suite;
using ClassIsland.Shared;

namespace ClassIsland.Controls.ActionSettingsControls;

/// <summary>
/// 执行拓展应用操作的第四代卡片设置面板：
/// 常用操作提供可视化参数（时长、人数、模式、方案名），避免普通用户手写 JSON；
/// 自定义模式保留完整操作标识与 JSON 参数编辑，并对无效输入做草稿拦截。
/// </summary>
public partial class SuiteInvokeActionSettingsControl : ActionEditorBase<SuiteInvokeActionSettings>
{
    private const int MaxCountdownSeconds = 86400;

    private sealed record IntChip(string Label, int Value);
    private sealed record StringChip(string Label, string Value);
    private sealed record BoolChip(string Label, bool Value);

    private static readonly IntChip[] PickCountOptions =
    [
        new("1 人", 1),
        new("2 人", 2),
        new("3 人", 3),
        new("5 人", 5)
    ];

    private static readonly StringChip[] ToolbarModeOptions =
    [
        new("鼠标模式", "Mouse"),
        new("桌面批注", "Annotating"),
        new("全屏白板", "Whiteboard"),
        new("视频展台", "Booth"),
        new("经典底栏", "ClassicBar"),
        new("环形悬浮球", "RadialBall")
    ];

    private static readonly BoolChip[] FoldedOptions =
    [
        new("收纳到屏边", true),
        new("展开悬浮条", false)
    ];

    private readonly ISuiteBusHostService? _hostService = IAppHost.TryGetService<ISuiteBusHostService>();
    private IReadOnlyList<SuiteActionPreset> _actionOptions = [];
    private bool _loading;

    public SuiteInvokeActionSettingsControl()
    {
        InitializeComponent();

        TimerDurationBox.Units = [DurationUnit.Seconds, DurationUnit.Minutes, DurationUnit.Hours];
        TimerDurationBox.Presets = [60, 180, 300, 600, 900, 1800];
        PickCountChips.ItemsSource = PickCountOptions;
        ToolbarModeChips.ItemsSource = ToolbarModeOptions;
        FoldedChips.ItemsSource = FoldedOptions;

        ModeTabs.SelectionChanged += (_, _) => OnModeChanged();
        AppComboBox.SelectionChanged += (_, _) => OnAppSelectionChanged();
        ActionChips.SelectionChanged += (_, _) => OnActionChipChanged();

        TimerDurationBox.PropertyChanged += (_, e) =>
        {
            if (e.Property == DurationBox.ValueProperty) OnTimerDurationEdited();
        };
        PickCountInput.ValueChanged += (_, _) => OnPickCountEdited();
        PickCountChips.SelectionChanged += (_, _) => OnPickCountChipSelected();
        ToolbarModeChips.SelectionChanged += (_, _) => OnToolbarModeSelected();
        FoldedChips.SelectionChanged += (_, _) => OnFoldedSelected();
        ProfileNameBox.TextChanged += (_, _) => OnProfileNameEdited();

        ActionIdBox.TextChanged += (_, _) => OnCustomEdited();
        ArgsJsonBox.TextChanged += (_, _) => OnCustomEdited();
        ColdLaunchCheckBox.IsCheckedChanged += (_, _) => OnColdLaunchChanged();
    }

    protected override void OnSettingsAttached()
    {
        _loading = true;
        try
        {
            AppComboBox.Items.Clear();
            var apps = SuiteAutomationCatalog.BuildAppOptions(_hostService, includeAnyOption: false, Settings.AppId);
            var appIndex = 0;
            for (var i = 0; i < apps.Count; i++)
            {
                AppComboBox.Items.Add(new ComboBoxItem { Content = apps[i].DisplayLabel, Tag = apps[i].AppId });
                if (string.Equals(apps[i].AppId, Settings.AppId, StringComparison.OrdinalIgnoreCase))
                {
                    appIndex = i;
                }
            }

            if (AppComboBox.Items.Count > 0)
            {
                AppComboBox.SelectedIndex = appIndex;
                if (string.IsNullOrWhiteSpace(Settings.AppId))
                {
                    Settings.AppId = apps[appIndex].AppId;
                }
            }

            RebuildActionChips();
            ColdLaunchCheckBox.IsChecked = Settings.AllowColdLaunch;
            ActionIdBox.Text = Settings.ActionId ?? string.Empty;
            ArgsJsonBox.Text = Settings.ArgsJson ?? string.Empty;

            var currentActionId = Settings.ActionId?.Trim() ?? string.Empty;
            var matchedPreset = FindChipByActionId(currentActionId);
            if (matchedPreset is not null)
            {
                ModeTabs.SelectedIndex = 0;
                ActionChips.SelectedItem = matchedPreset;
                SyncStructuredControlsFromArgs(currentActionId, Settings.ArgsJson);
            }
            else if (string.IsNullOrEmpty(currentActionId))
            {
                ModeTabs.SelectedIndex = 1;
                ActionChips.SelectedItem = null;
            }
            else
            {
                ModeTabs.SelectedIndex = 1;
                ActionChips.SelectedItem = null;
            }
        }
        finally
        {
            _loading = false;
        }

        RefreshView(writeBackCustom: false);
    }

    private void RebuildActionChips()
    {
        _actionOptions = SuiteAutomationCatalog.BuildActionOptions(_hostService, Settings.AppId);
        ActionChips.ItemsSource = _actionOptions;
    }

    private SuiteActionPreset? FindChipByActionId(string? actionId)
    {
        if (string.IsNullOrWhiteSpace(actionId)) return null;
        return _actionOptions.FirstOrDefault(a =>
            string.Equals(a.ActionId, actionId.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private void OnModeChanged()
    {
        if (_loading) return;

        var isCustom = ModeTabs.SelectedIndex == 1;
        _loading = true;
        try
        {
            if (!isCustom)
            {
                var matched = FindChipByActionId(Settings.ActionId) ?? _actionOptions.FirstOrDefault();
                ActionChips.SelectedItem = matched;
                if (matched is not null)
                {
                    if (!string.Equals(Settings.ActionId, matched.ActionId, StringComparison.OrdinalIgnoreCase))
                    {
                        Settings.ActionId = matched.ActionId;
                        Settings.ArgsJson = matched.DefaultArgsJson;
                        Settings.AllowColdLaunch = matched.DefaultColdLaunch;
                        ColdLaunchCheckBox.IsChecked = matched.DefaultColdLaunch;
                    }

                    ActionIdBox.Text = Settings.ActionId;
                    ArgsJsonBox.Text = Settings.ArgsJson;
                    SyncStructuredControlsFromArgs(Settings.ActionId, Settings.ArgsJson);
                }
            }
            else
            {
                ActionIdBox.Text = Settings.ActionId ?? string.Empty;
                ArgsJsonBox.Text = Settings.ArgsJson ?? string.Empty;
            }
        }
        finally
        {
            _loading = false;
        }

        RefreshView(writeBackCustom: false);
    }

    private void OnAppSelectionChanged()
    {
        if (_loading) return;
        if (AppComboBox.SelectedItem is ComboBoxItem { Tag: string appId })
        {
            Settings.AppId = appId;
            _loading = true;
            try
            {
                RebuildActionChips();
                ActionChips.SelectedItem = FindChipByActionId(Settings.ActionId);
            }
            finally
            {
                _loading = false;
            }

            RefreshView(writeBackCustom: false);
        }
    }

    private void OnActionChipChanged()
    {
        if (_loading) return;
        if (ActionChips.SelectedItem is not SuiteActionPreset preset) return;

        _loading = true;
        try
        {
            var actionChanged = !string.Equals(Settings.ActionId, preset.ActionId, StringComparison.OrdinalIgnoreCase);
            Settings.ActionId = preset.ActionId;
            ActionIdBox.Text = preset.ActionId;

            if (actionChanged)
            {
                Settings.ArgsJson = preset.DefaultArgsJson;
                ArgsJsonBox.Text = preset.DefaultArgsJson;
                Settings.AllowColdLaunch = preset.DefaultColdLaunch;
                ColdLaunchCheckBox.IsChecked = preset.DefaultColdLaunch;
            }

            SyncStructuredControlsFromArgs(preset.ActionId, Settings.ArgsJson);
        }
        finally
        {
            _loading = false;
        }

        RefreshView(writeBackCustom: false);
    }

    private void OnTimerDurationEdited()
    {
        if (_loading) return;
        var val = TimerDurationBox.Value;
        if (!double.IsNaN(val) && val >= 1 && val <= MaxCountdownSeconds &&
            Math.Abs(val - Math.Round(val)) <= 1e-9)
        {
            var seconds = (int)Math.Round(val);
            WriteStructuredArgs(JsonSerializer.Serialize(new { seconds }));
        }

        RefreshView(writeBackCustom: false);
    }

    private void OnPickCountEdited()
    {
        if (_loading) return;
        var count = (int)Math.Clamp(Math.Round((double)(PickCountInput.Value ?? 1)), 1, 20);
        _loading = true;
        PickCountChips.SelectedItem = PickCountOptions.FirstOrDefault(x => x.Value == count);
        _loading = false;
        WriteStructuredArgs(JsonSerializer.Serialize(new { count }));
        RefreshView(writeBackCustom: false);
    }

    private void OnPickCountChipSelected()
    {
        if (_loading) return;
        if (PickCountChips.SelectedItem is not IntChip chip) return;
        _loading = true;
        PickCountInput.Value = chip.Value;
        _loading = false;
        WriteStructuredArgs(JsonSerializer.Serialize(new { count = chip.Value }));
        RefreshView(writeBackCustom: false);
    }

    private void OnToolbarModeSelected()
    {
        if (_loading) return;
        if (ToolbarModeChips.SelectedItem is not StringChip chip) return;
        WriteStructuredArgs(JsonSerializer.Serialize(new { mode = chip.Value }));
        RefreshView(writeBackCustom: false);
    }

    private void OnFoldedSelected()
    {
        if (_loading) return;
        if (FoldedChips.SelectedItem is not BoolChip chip) return;
        WriteStructuredArgs(JsonSerializer.Serialize(new { folded = chip.Value }));
        RefreshView(writeBackCustom: false);
    }

    private void OnProfileNameEdited()
    {
        if (_loading) return;
        var profile = ProfileNameBox.Text?.Trim() ?? string.Empty;
        WriteStructuredArgs(JsonSerializer.Serialize(new { profile }));
        RefreshView(writeBackCustom: false);
    }

    private void OnCustomEdited()
    {
        if (_loading) return;
        RefreshView(writeBackCustom: true);
    }

    private void OnColdLaunchChanged()
    {
        if (_loading) return;
        Settings.AllowColdLaunch = ColdLaunchCheckBox.IsChecked == true;
        RefreshView(writeBackCustom: false);
    }

    private void WriteStructuredArgs(string json)
    {
        Settings.ArgsJson = json;
        _loading = true;
        ArgsJsonBox.Text = json;
        _loading = false;
    }

    private void SyncStructuredControlsFromArgs(string? actionId, string? argsJson)
    {
        switch (actionId?.Trim().ToLowerInvariant())
        {
            case "inkglide.timer.start":
            {
                var seconds = TryReadIntArg(argsJson, "seconds", 300);
                TimerDurationBox.Value = Math.Clamp(seconds, 1, MaxCountdownSeconds);
                break;
            }
            case "inkglide.frandom.pick":
            {
                var count = Math.Clamp(TryReadIntArg(argsJson, "count", 1), 1, 20);
                PickCountInput.Value = count;
                PickCountChips.SelectedItem = PickCountOptions.FirstOrDefault(x => x.Value == count);
                break;
            }
            case "inkglide.toolbar.setmode":
            {
                var mode = TryReadStringArg(argsJson, "mode", "Whiteboard");
                ToolbarModeChips.SelectedItem = ToolbarModeOptions.FirstOrDefault(x =>
                    string.Equals(x.Value, mode, StringComparison.OrdinalIgnoreCase)) ?? ToolbarModeOptions[2];
                break;
            }
            case "inkglide.toolbar.setfolded":
            {
                var folded = TryReadBoolArg(argsJson, "folded", true);
                FoldedChips.SelectedItem = FoldedOptions.FirstOrDefault(x => x.Value == folded) ?? FoldedOptions[0];
                break;
            }
            case "inkglide.frandom.switchprofile":
            {
                ProfileNameBox.Text = TryReadStringArg(argsJson, "profile", string.Empty);
                break;
            }
        }
    }

    private void UpdateParameterPanelVisibility(bool isCustom, string actionId)
    {
        var key = isCustom ? string.Empty : actionId.Trim().ToLowerInvariant();
        TimerParamPanel.IsVisible = key == "inkglide.timer.start";
        PickCountParamPanel.IsVisible = key == "inkglide.frandom.pick";
        ModeParamPanel.IsVisible = key == "inkglide.toolbar.setmode";
        FoldedParamPanel.IsVisible = key == "inkglide.toolbar.setfolded";
        ProfileParamPanel.IsVisible = key == "inkglide.frandom.switchprofile";
    }

    private void RefreshView(bool writeBackCustom)
    {
        var isCustom = ModeTabs.SelectedIndex == 1;
        PresetPanel.IsVisible = !isCustom;
        CustomPanel.IsVisible = isCustom;

        var appId = Settings.AppId?.Trim() ?? "inkglide";
        var peerStatus = SuiteAutomationCatalog.GetPeerRuntimeStatus(_hostService, appId);
        var appName = peerStatus.DisplayName;

        if (!peerStatus.IsInstalled && !peerStatus.IsOnline)
        {
            AppNotice.Text = $"尚未检测到已安装的 {appName}，当前配置会保留，待应用安装后即可正常执行。";
            AppNotice.IsVisible = true;
        }
        else
        {
            AppNotice.IsVisible = false;
        }

        if (isCustom)
        {
            UpdateParameterPanelVisibility(isCustom: true, string.Empty);
            RefreshCustomMode(appName, peerStatus, writeBackCustom);
            return;
        }

        var actionId = Settings.ActionId?.Trim() ?? string.Empty;
        UpdateParameterPanelVisibility(isCustom: false, actionId);
        RefreshPresetMode(appName, peerStatus, actionId);
    }

    private void RefreshPresetMode(string appName, SuitePeerRuntimeStatus peerStatus, string actionId)
    {
        var preset = FindChipByActionId(actionId) ?? SuiteAutomationCatalog.FindActionPreset(actionId);
        Card.Glyph = preset?.Glyph ?? FluentIcons.PlugConnectedRegular;

        // 校验倒计时可视化输入，防止空值或越界静默覆盖有效值。
        if (string.Equals(actionId, "inkglide.timer.start", StringComparison.OrdinalIgnoreCase))
        {
            var val = TimerDurationBox.Value;
            string? timerErr = null;
            if (double.IsNaN(val))
                timerErr = "请输入有效的倒计时时长";
            else if (val < 1 || val > MaxCountdownSeconds)
                timerErr = "倒计时时长需在 1 秒至 24 小时之间";
            else if (Math.Abs(val - Math.Round(val)) > 1e-9)
                timerErr = "倒计时时长需为整秒数";

            if (timerErr is not null)
            {
                var fallbackSeconds = Math.Clamp(TryReadIntArg(Settings.ArgsJson, "seconds", 300), 1, MaxCountdownSeconds);
                Card.Summary = "时长格式无效";
                Card.IsInvalid = true;
                Echo.Set(timerErr, $"草稿尚未保存，当前保留为 {SuiteAutomationCatalog.FormatDuration(fallbackSeconds)}。", NoteLevel.Error);
                Note.Set(null);
                UpdateFooter(preset, actionId, Settings.ArgsJson);
                return;
            }
        }

        var (shortSummary, headline, extraNote) = DescribeActionIntent(appName, actionId, Settings.ArgsJson, preset);
        var behaviorDetail = BuildBehaviorDetail(appName, peerStatus, preset);

        Card.Summary = shortSummary;
        Card.IsInvalid = false;
        Echo.Set(headline, behaviorDetail);

        if (!string.IsNullOrEmpty(extraNote))
        {
            Note.Set(extraNote, NoteLevel.Warning);
        }
        else if (!string.IsNullOrWhiteSpace(preset?.Description))
        {
            Note.Set(preset.Description, NoteLevel.Info);
        }
        else
        {
            Note.Set(null);
        }

        UpdateFooter(preset, actionId, Settings.ArgsJson);
    }

    private void RefreshCustomMode(string appName, SuitePeerRuntimeStatus peerStatus, bool writeBack)
    {
        var rawActionId = ActionIdBox.Text ?? string.Empty;
        var rawArgs = ArgsJsonBox.Text ?? string.Empty;
        var trimmedId = rawActionId.Trim();
        var trimmedArgs = rawArgs.Trim();

        if (rawActionId.Any(char.IsWhiteSpace))
        {
            Card.Glyph = FluentIcons.PlugConnectedRegular;
            Card.Summary = "操作标识格式无效";
            Card.IsInvalid = true;
            Echo.Set("操作标识不能包含空格", "草稿尚未保存，请移除空白字符。", NoteLevel.Error);
            Note.Set("例如 inkglide.canvas.saveAndClear。", NoteLevel.Warning);
            UpdateFooter(null, Settings.ActionId, Settings.ArgsJson);
            return;
        }

        if (!string.IsNullOrEmpty(trimmedArgs))
        {
            try
            {
                using var _ = JsonDocument.Parse(trimmedArgs);
            }
            catch
            {
                // 无效 JSON 不写回 Settings.ArgsJson，保留上一次有效配置。
                Card.Glyph = FluentIcons.PlugConnectedRegular;
                Card.Summary = "附加参数格式无效";
                Card.IsInvalid = true;
                Echo.Set("附加参数不是合法的 JSON 格式", "草稿尚未保存，请检查引号、逗号与大括号。", NoteLevel.Error);
                Note.Set("标准 JSON 键名与字符串均需使用双引号，例如 {\"seconds\":300}。", NoteLevel.Error);
                UpdateFooter(null, Settings.ActionId, Settings.ArgsJson);
                return;
            }
        }

        if (writeBack)
        {
            Settings.ActionId = trimmedId;
            Settings.ArgsJson = trimmedArgs;
        }

        if (string.IsNullOrEmpty(trimmedId))
        {
            Card.Glyph = FluentIcons.PlugConnectedRegular;
            Card.Summary = "未指定操作";
            Card.IsInvalid = false;
            Echo.Set("填写要执行的拓展应用操作标识", "可直接切回「常用操作」点选内置动作，或在此输入自定义标识。");
            Note.Set("操作标识为空时执行会失败。", NoteLevel.Warning);
            UpdateFooter(null, string.Empty, string.Empty);
            return;
        }

        var preset = FindChipByActionId(trimmedId) ?? SuiteAutomationCatalog.FindActionPreset(trimmedId);
        var (shortSummary, headline, _) = DescribeActionIntent(appName, trimmedId, trimmedArgs, preset);
        Card.Glyph = preset?.Glyph ?? FluentIcons.PlugConnectedRegular;
        Card.Summary = shortSummary;
        Card.IsInvalid = false;
        Echo.Set(headline, BuildBehaviorDetail(appName, peerStatus, preset));

        if (preset is not null)
        {
            Note.Set($"已识别为标准操作「{preset.DisplayName}」，可切回「常用操作」使用可视化参数。", NoteLevel.Info);
        }
        else
        {
            Note.Set("将向目标拓展应用直接发送该自定义操作请求。", NoteLevel.Info);
        }

        UpdateFooter(preset, trimmedId, trimmedArgs);
    }

    private static (string Summary, string Headline, string? WarningNote) DescribeActionIntent(
        string appName,
        string actionId,
        string? argsJson,
        SuiteActionPreset? preset)
    {
        switch (actionId.Trim().ToLowerInvariant())
        {
            case "inkglide.canvas.saveandclear":
                return ($"{appName} · 保存并清屏", "保存当前屏幕批注并清空画布", null);

            case "inkglide.toolbar.setmode":
            {
                var mode = TryReadStringArg(argsJson, "mode", "Whiteboard");
                var modeLabel = ToolbarModeOptions.FirstOrDefault(x =>
                    string.Equals(x.Value, mode, StringComparison.OrdinalIgnoreCase))?.Label ?? mode;
                return ($"{appName} · {modeLabel}", $"切换 {appName} 到「{modeLabel}」", null);
            }

            case "inkglide.toolbar.setfolded":
            {
                var folded = TryReadBoolArg(argsJson, "folded", true);
                return folded
                    ? ($"{appName} · 收纳悬浮条", "将桌面批注悬浮条收纳到屏幕边缘", null)
                    : ($"{appName} · 展开悬浮条", "展开桌面批注悬浮条", null);
            }

            case "inkglide.booth.toggle":
                return ($"{appName} · 开关展台", $"一键开关 {appName} 视频展台", null);

            case "inkglide.frandom.pick":
            {
                var count = Math.Clamp(TryReadIntArg(argsJson, "count", 1), 1, 20);
                return ($"{appName} · 点名 {count} 人", $"在 {appName} 中快速点名 {count} 名同学", null);
            }

            case "inkglide.frandom.lottery":
                return ($"{appName} · 奖池抽奖", $"在 {appName} 中执行奖池抽奖", null);

            case "inkglide.frandom.switchprofile":
            {
                var profile = TryReadStringArg(argsJson, "profile", string.Empty).Trim();
                return string.IsNullOrEmpty(profile)
                    ? ($"{appName} · 切换点名方案", "切换点名名单或课堂编排方案", "建议填写具体的班级名册或方案名称。")
                    : ($"{appName} · 方案「{profile}」", $"切换点名方案为「{profile}」", null);
            }

            case "inkglide.timer.start":
            {
                var seconds = Math.Clamp(TryReadIntArg(argsJson, "seconds", 300), 1, MaxCountdownSeconds);
                var text = SuiteAutomationCatalog.FormatDuration(seconds);
                return ($"{appName} · 倒计时 {text}", $"启动 {text} 课堂倒计时", null);
            }

            case "inkglide.palm.calibrate":
                return ($"{appName} · 手掌擦校准", "打开手掌擦面积校准界面", null);

            default:
            {
                var label = preset?.DisplayName ?? actionId;
                return ($"{appName} · {label}", $"在 {appName} 中执行「{label}」", null);
            }
        }
    }

    private string BuildBehaviorDetail(string appName, SuitePeerRuntimeStatus peerStatus, SuiteActionPreset? preset)
    {
        var launchPart = Settings.AllowColdLaunch
            ? $"若 {appName} 未运行将自动启动"
            : $"仅在 {appName} 已运行时执行";
        var onlinePart = peerStatus.IsOnline ? "当前在线" : (peerStatus.IsInstalled ? "当前未运行" : "尚未安装");
        var revertPart = preset?.SupportsRevert == true ? "支持自动化恢复" : "一次性执行";
        return $"{launchPart} · {onlinePart} · {revertPart}";
    }

    private void UpdateFooter(SuiteActionPreset? preset, string? actionId, string? argsJson)
    {
        RevertHint.Text = preset?.SupportsRevert == true
            ? "开启「启用恢复」后，退出条件时将通知恢复"
            : "一次性操作（不随自动化恢复撤回）";

        var preview = string.IsNullOrWhiteSpace(actionId)
            ? string.Empty
            : (string.IsNullOrWhiteSpace(argsJson) ? actionId.Trim() : $"{actionId.Trim()} {argsJson.Trim()}");
        CommandPreview.Text = preview;
        ToolTip.SetTip(CommandPreview, string.IsNullOrEmpty(preview) ? null : preview);
    }

    private static int TryReadIntArg(string? argsJson, string propertyName, int fallback)
    {
        if (string.IsNullOrWhiteSpace(argsJson)) return fallback;
        try
        {
            using var doc = JsonDocument.Parse(argsJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty(propertyName, out var prop) &&
                prop.TryGetInt32(out var value))
            {
                return value;
            }
        }
        catch
        {
            // 非法或非对象 JSON 时回退默认值。
        }

        return fallback;
    }

    private static string TryReadStringArg(string? argsJson, string propertyName, string fallback)
    {
        if (string.IsNullOrWhiteSpace(argsJson)) return fallback;
        try
        {
            using var doc = JsonDocument.Parse(argsJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty(propertyName, out var prop) &&
                prop.ValueKind == JsonValueKind.String)
            {
                return prop.GetString() ?? fallback;
            }
        }
        catch
        {
            // 非法或非对象 JSON 时回退默认值。
        }

        return fallback;
    }

    private static bool TryReadBoolArg(string? argsJson, string propertyName, bool fallback)
    {
        if (string.IsNullOrWhiteSpace(argsJson)) return fallback;
        try
        {
            using var doc = JsonDocument.Parse(argsJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty(propertyName, out var prop) &&
                (prop.ValueKind == JsonValueKind.True || prop.ValueKind == JsonValueKind.False))
            {
                return prop.GetBoolean();
            }
        }
        catch
        {
            // 非法或非对象 JSON 时回退默认值。
        }

        return fallback;
    }
}
