using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Controls.Automation;
using ClassIsland.Core.Icons;
using ClassIsland.Models.Automation.Triggers;

namespace ClassIsland.Controls.TriggerSettingsControls;

/// <summary>
/// 调用 Uri 时触发器设置面板：输入路径后缀，实时拼出完整执行/恢复链接并校验常见错误。
/// 设置字段 <c>UriSuffix</c> 不变。
/// </summary>
public partial class UriTriggerSettingsControl : TriggerEditorBase<UriTriggerSettings>
{
    private static readonly string RunPrefix =
        $"{IUriNavigationService.UriScheme}://{IUriNavigationService.UriDomainApp}/api/automation/run/";

    private static readonly string RevertPrefix =
        $"{IUriNavigationService.UriScheme}://{IUriNavigationService.UriDomainApp}/api/automation/revert/";

    private bool _loading;
    private string? _extractableSuffix;

    public UriTriggerSettingsControl()
    {
        InitializeComponent();
        SuffixInput.TextChanged += (_, _) => OnSuffixEdited();
    }

    protected override void OnSettingsAttached()
    {
        Card.Glyph = FluentIcons.LinkRegular;
        _loading = true;
        SuffixInput.Text = Settings.UriSuffix;
        _loading = false;
        RefreshView(Settings.UriSuffix, writeBack: false);
    }

    private void OnSuffixEdited()
    {
        if (_loading) return;
        RefreshView(SuffixInput.Text ?? "", writeBack: true);
    }

    private void RefreshView(string raw, bool writeBack)
    {
        _extractableSuffix = null;
        PrefixNotice.IsVisible = false;

        // 空值是新建条目的常态：保持中性引导，不标红制造焦虑。
        if (string.IsNullOrEmpty(raw))
        {
            if (writeBack) Settings.UriSuffix = "";
            Card.Summary = "尚未设置 Uri 后缀";
            Card.IsInvalid = false;
            Echo.Set("请设置触发路径后缀", $"外部程序或快捷方式访问 {RunPrefix}… 即可触发");
            Note.Set("支持多段路径（如 classroom/bell），区分大小写。");
            Footer.IsVisible = false;
            return;
        }

        // 检查是否误粘贴了完整协议链接，提供一键提取。
        if (TryExtractFromFullUri(raw, out var extracted))
        {
            _extractableSuffix = extracted;
            Card.Summary = "Uri 路径格式无效";
            Card.IsInvalid = true;
            Echo.Set("这里只需填写后缀，不需要完整链接", "当前草稿未保存，原有配置不受影响", NoteLevel.Error);
            PrefixNotice.Text = string.IsNullOrEmpty(extracted)
                ? "检测到完整的协议前缀，请仅填写前缀后面的自定义后缀。"
                : $"检测到完整链接，可一键提取路径后缀为「{extracted}」。";
            ExtractSuffixButton.IsVisible = !string.IsNullOrEmpty(extracted);
            PrefixNotice.IsVisible = true;
            Note.Set(null);
            Footer.IsVisible = false;
            return;
        }

        var error = ValidateSuffix(raw);
        if (error != null)
        {
            // 无效输入不写回 Settings，保留上一次有效值。
            Card.Summary = "Uri 路径格式无效";
            Card.IsInvalid = true;
            Echo.Set(error, "当前草稿未保存，修正后自动生效", NoteLevel.Error);
            Note.Set("后缀不能包含空格、问号（?）、井号（#）或首尾斜杠（/）。", NoteLevel.Warning);
            Footer.IsVisible = false;
            return;
        }

        if (writeBack) Settings.UriSuffix = raw;
        var runUri = RunPrefix + raw;
        var revertUri = RevertPrefix + raw;

        Card.Summary = $"Uri：{raw}";
        Card.IsInvalid = false;
        Echo.Set($"收到「{raw}」调用时触发", $"执行链接：{runUri}");
        Note.Set($"如需通过链接触发恢复分支，请访问：{revertUri}");
        RunUriText.Text = runUri;
        ToolTip.SetTip(RunUriText, runUri);
        Footer.IsVisible = true;
    }

    private static bool TryExtractFromFullUri(string raw, out string extracted)
    {
        extracted = "";
        var trimmed = raw.Trim();
        if (trimmed.StartsWith(RunPrefix, StringComparison.OrdinalIgnoreCase))
        {
            extracted = trimmed[RunPrefix.Length..].Trim('/');
            return true;
        }

        if (trimmed.StartsWith(RevertPrefix, StringComparison.OrdinalIgnoreCase))
        {
            extracted = trimmed[RevertPrefix.Length..].Trim('/');
            return true;
        }

        if (trimmed.Contains("://", StringComparison.Ordinal))
        {
            return true;
        }

        return false;
    }

    private static string? ValidateSuffix(string value)
    {
        if (value.Any(char.IsWhiteSpace))
            return "路径后缀不能包含空格或换行";
        if (value.Contains('?') || value.Contains('#'))
            return "路径后缀不能包含 ? 或 #（导航器不会匹配查询参数与片段）";
        if (value.StartsWith('/') || value.EndsWith('/') || value.Contains("//", StringComparison.Ordinal))
            return "请不要以斜杠开头/结尾，或包含连续斜杠";
        if (value.Contains('\\'))
            return "请使用正斜杠（/）分隔路径段，不要使用反斜杠";
        return null;
    }

    private void ExtractSuffixButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_extractableSuffix)) return;
        SuffixInput.Text = _extractableSuffix;
    }

    private async void CopyRunButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(Settings.UriSuffix)) return;
        await CopyWithFeedbackAsync(RunPrefix + Settings.UriSuffix, CopyRunIconText, "复制");
    }

    private async void CopyRevertButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(Settings.UriSuffix)) return;
        await CopyWithFeedbackAsync(RevertPrefix + Settings.UriSuffix, CopyRevertIconText, "复制恢复链接");
    }

    private async Task CopyWithFeedbackAsync(string text, ClassIsland.Core.Controls.IconText iconText, string defaultLabel)
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard) return;
        await clipboard.SetTextAsync(text);
        iconText.Text = "已复制";
        await Task.Delay(1500);
        iconText.Text = defaultLabel;
    }
}
