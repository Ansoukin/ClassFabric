using System;
using System.Linq;
using Avalonia.Controls;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Controls.Automation;
using ClassIsland.Core.Icons;
using ClassIsland.Models.Automation.Triggers;
using ClassIsland.Services.Suite;
using ClassIsland.Shared;

namespace ClassIsland.Controls.TriggerSettingsControls;

/// <summary>
/// 拓展应用事件触发器的第四代卡片设置面板：
/// 常用事件通过胶囊直接点选，不暴露底层事件标识；自定义模式提供标识输入与格式校验。
/// </summary>
public partial class SuiteEventTriggerSettingsControl : TriggerEditorBase<SuiteEventTriggerSettings>
{
    private readonly ISuiteBusHostService? _hostService = IAppHost.TryGetService<ISuiteBusHostService>();
    private bool _loading;

    public SuiteEventTriggerSettingsControl()
    {
        InitializeComponent();
        EventChips.ItemsSource = SuiteAutomationCatalog.StandardEvents;

        ModeTabs.SelectionChanged += (_, _) => OnModeChanged();
        AppComboBox.SelectionChanged += (_, _) => OnAppSelectionChanged();
        EventChips.SelectionChanged += (_, _) => OnEventChipChanged();
        EventIdBox.TextChanged += (_, _) => OnCustomEventIdEdited();
    }

    protected override void OnSettingsAttached()
    {
        _loading = true;
        try
        {
            AppComboBox.Items.Clear();
            var apps = SuiteAutomationCatalog.BuildAppOptions(_hostService, includeAnyOption: true, Settings.AppId);
            var selectedAppIndex = 0;
            for (var i = 0; i < apps.Count; i++)
            {
                AppComboBox.Items.Add(new ComboBoxItem { Content = apps[i].DisplayLabel, Tag = apps[i].AppId });
                if (string.Equals(apps[i].AppId, Settings.AppId ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                {
                    selectedAppIndex = i;
                }
            }

            if (AppComboBox.Items.Count > 0)
            {
                AppComboBox.SelectedIndex = selectedAppIndex;
            }

            var currentEventId = Settings.EventId?.Trim() ?? string.Empty;
            var preset = SuiteAutomationCatalog.FindEventPreset(currentEventId);
            EventIdBox.Text = currentEventId;

            if (preset is not null)
            {
                ModeTabs.SelectedIndex = 0;
                EventChips.SelectedItem = preset;
            }
            else if (string.IsNullOrEmpty(currentEventId))
            {
                ModeTabs.SelectedIndex = 0;
                EventChips.SelectedItem = null;
            }
            else
            {
                ModeTabs.SelectedIndex = 1;
                EventChips.SelectedItem = null;
            }
        }
        finally
        {
            _loading = false;
        }

        RefreshView(writeBack: false);
    }

    private void OnModeChanged()
    {
        if (_loading) return;

        var isCustom = ModeTabs.SelectedIndex == 1;
        if (!isCustom)
        {
            var matched = SuiteAutomationCatalog.FindEventPreset(Settings.EventId);
            _loading = true;
            EventChips.SelectedItem = matched ?? SuiteAutomationCatalog.StandardEvents.FirstOrDefault();
            _loading = false;

            if (EventChips.SelectedItem is SuiteEventPreset preset)
            {
                Settings.EventId = preset.EventId;
                _loading = true;
                EventIdBox.Text = preset.EventId;
                _loading = false;
            }
        }
        else
        {
            _loading = true;
            EventIdBox.Text = Settings.EventId ?? string.Empty;
            _loading = false;
        }

        RefreshView(writeBack: false);
    }

    private void OnAppSelectionChanged()
    {
        if (_loading) return;
        if (AppComboBox.SelectedItem is ComboBoxItem { Tag: string appId })
        {
            Settings.AppId = appId;
            RefreshView(writeBack: false);
        }
    }

    private void OnEventChipChanged()
    {
        if (_loading) return;
        if (EventChips.SelectedItem is SuiteEventPreset preset)
        {
            Settings.EventId = preset.EventId;
            _loading = true;
            EventIdBox.Text = preset.EventId;
            _loading = false;
            RefreshView(writeBack: false);
        }
    }

    private void OnCustomEventIdEdited()
    {
        if (_loading) return;
        RefreshView(writeBack: true);
    }

    private void RefreshView(bool writeBack)
    {
        var isCustom = ModeTabs.SelectedIndex == 1;
        PresetPanel.IsVisible = !isCustom;
        CustomPanel.IsVisible = isCustom;

        var appId = Settings.AppId?.Trim() ?? string.Empty;
        var peerStatus = SuiteAutomationCatalog.GetPeerRuntimeStatus(_hostService, appId);
        var appName = peerStatus.DisplayName;

        UpdateAppStatusFeedback(appId, peerStatus);

        var rawEventId = isCustom
            ? (EventIdBox.Text ?? string.Empty)
            : (Settings.EventId ?? string.Empty);
        var trimmed = rawEventId.Trim();

        if (isCustom && rawEventId.Any(char.IsWhiteSpace))
        {
            // 无效格式不写回 Settings.EventId，保留上一次有效值。
            Card.Glyph = FluentIcons.PlugConnectedRegular;
            Card.Summary = "事件标识格式无效";
            Card.IsInvalid = true;
            Echo.Set("事件标识不能包含空格", "草稿尚未保存，请移除空白字符。", NoteLevel.Error);
            Note.Set("建议使用小写字母、数字和点号分隔，例如 inkglide.whiteboard.entered。", NoteLevel.Warning);
            EventIdPreview.Text = string.IsNullOrWhiteSpace(Settings.EventId) ? string.Empty : Settings.EventId;
            ToolTip.SetTip(EventIdPreview, EventIdPreview.Text);
            return;
        }

        if (writeBack)
        {
            Settings.EventId = trimmed;
        }

        if (string.IsNullOrEmpty(trimmed))
        {
            Card.Glyph = FluentIcons.PlugConnectedRegular;
            Card.Summary = "未选择事件";
            Card.IsInvalid = false;
            Echo.Set("选择要监听的拓展应用事件", isCustom
                ? "填写拓展应用上报的事件标识后生效。"
                : "点选下方常用事件胶囊，即可在对应时刻触发此自动化。");
            Note.Set("未选择事件时，本触发器不会生效。", NoteLevel.Warning);
            EventIdPreview.Text = string.Empty;
            ToolTip.SetTip(EventIdPreview, null);
            return;
        }

        var preset = SuiteAutomationCatalog.FindEventPreset(trimmed);
        var eventLabel = preset?.DisplayName ?? trimmed;
        Card.Glyph = preset?.Glyph ?? FluentIcons.PlugConnectedRegular;
        Card.Summary = $"{appName} · {eventLabel}";
        Card.IsInvalid = false;

        var headline = string.IsNullOrEmpty(appId)
            ? $"任意拓展应用{FormatEventPhrase(eventLabel)}时触发"
            : $"{appName} {FormatEventPhrase(eventLabel)}时触发";
        var detail = preset?.Description ?? $"监听拓展应用上报的自定义事件「{trimmed}」。";
        Echo.Set(headline, detail);

        if (preset is not null && isCustom)
        {
            Note.Set($"已识别为标准事件「{preset.DisplayName}」，可直接切回「常用事件」管理。", NoteLevel.Info);
        }
        else if (preset is null)
        {
            Note.Set("自定义事件将在拓展应用通过协同总线上报匹配标识时触发。", NoteLevel.Info);
        }
        else
        {
            Note.Set(null);
        }

        EventIdPreview.Text = trimmed;
        ToolTip.SetTip(EventIdPreview, trimmed);
    }

    private void UpdateAppStatusFeedback(string appId, SuitePeerRuntimeStatus status)
    {
        if (string.IsNullOrEmpty(appId))
        {
            AppNotice.IsVisible = false;
            StatusHint.Text = "监听所有已连接的拓展应用";
            return;
        }

        if (!status.IsInstalled && !status.IsOnline)
        {
            AppNotice.Text = $"尚未检测到已安装的 {status.DisplayName}，配置会保留，安装并运行后自动生效。";
            AppNotice.IsVisible = true;
            StatusHint.Text = $"{status.DisplayName} 尚未安装";
            return;
        }

        AppNotice.IsVisible = false;
        StatusHint.Text = status.IsOnline
            ? $"{status.DisplayName} 当前在线"
            : $"{status.DisplayName} 未运行，启动后自动监听";
    }

    private static string FormatEventPhrase(string eventLabel)
    {
        return eventLabel.StartsWith("进入", StringComparison.Ordinal) ||
               eventLabel.StartsWith("退出", StringComparison.Ordinal) ||
               eventLabel.StartsWith("打开", StringComparison.Ordinal) ||
               eventLabel.StartsWith("完成", StringComparison.Ordinal)
            ? eventLabel
            : $"发生「{eventLabel}」";
    }
}
