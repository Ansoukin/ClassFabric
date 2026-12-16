using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using ClassIsland.Assets.Localization.Controls.AutomationTriggers;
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
            Card.Summary = Localization.UriSummaryEmpty;
            Card.IsInvalid = false;
            Echo.Set(Localization.UriEchoEmptyTitle, string.Format(Localization.UriEchoEmptyDescFmt, RunPrefix));
            Note.Set(Localization.UriNoteEmpty);
            Footer.IsVisible = false;
            return;
        }

        // 检查是否误粘贴了完整协议链接，提供一键提取。
        if (TryExtractFromFullUri(raw, out var extracted))
        {
            _extractableSuffix = extracted;
            Card.Summary = Localization.UriSummaryInvalid;
            Card.IsInvalid = true;
            Echo.Set(Localization.UriEchoPrefixTitle, Localization.UriEchoDraftUnsaved, NoteLevel.Error);
            PrefixNotice.Text = string.IsNullOrEmpty(extracted)
                ? Localization.UriPrefixOnlyNotice
                : string.Format(Localization.UriPrefixExtractableNoticeFmt, extracted);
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
            Card.Summary = Localization.UriSummaryInvalid;
            Card.IsInvalid = true;
            Echo.Set(error, Localization.UriEchoFixHint, NoteLevel.Error);
            Note.Set(Localization.UriNoteInvalidChars, NoteLevel.Warning);
            Footer.IsVisible = false;
            return;
        }

        if (writeBack) Settings.UriSuffix = raw;
        var runUri = RunPrefix + raw;
        var revertUri = RevertPrefix + raw;

        Card.Summary = string.Format(Localization.UriSummaryValidFmt, raw);
        Card.IsInvalid = false;
        Echo.Set(string.Format(Localization.UriEchoValidTitleFmt, raw), string.Format(Localization.UriEchoValidDescFmt, runUri));
        Note.Set(string.Format(Localization.UriNoteRevertFmt, revertUri));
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
            return Localization.UriErrWhitespace;
        if (value.Contains('?') || value.Contains('#'))
            return Localization.UriErrQueryOrFragment;
        if (value.StartsWith('/') || value.EndsWith('/') || value.Contains("//", StringComparison.Ordinal))
            return Localization.UriErrSlashes;
        if (value.Contains('\\'))
            return Localization.UriErrBackslash;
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
        await CopyWithFeedbackAsync(RunPrefix + Settings.UriSuffix, CopyRunIconText, Localization.UriCopy);
    }

    private async void CopyRevertButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(Settings.UriSuffix)) return;
        await CopyWithFeedbackAsync(RevertPrefix + Settings.UriSuffix, CopyRevertIconText, Localization.UriCopyRevert);
    }

    private async Task CopyWithFeedbackAsync(string text, ClassIsland.Core.Controls.IconText iconText, string defaultLabel)
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard) return;
        await clipboard.SetTextAsync(text);
        iconText.Text = Localization.UriCopied;
        await Task.Delay(1500);
        iconText.Text = defaultLabel;
    }
}
