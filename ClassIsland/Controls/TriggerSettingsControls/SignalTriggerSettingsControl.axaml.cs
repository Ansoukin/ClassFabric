using System.Linq;
using Avalonia.Interactivity;
using ClassIsland.Assets.Localization.Controls.AutomationTriggers;
using ClassIsland.Core.Controls.Automation;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Icons;
using ClassIsland.Models.Automation.Triggers;
using ClassIsland.Services.Automation;
using ClassIsland.Shared;

namespace ClassIsland.Controls.TriggerSettingsControls;

/// <summary>
/// 收到信号时：带候选的文本框 + 行下一句话（当前由谁发出）。设置字段 <c>SignalName</c> 不变。
/// </summary>
/// <summary>
/// 收到信号时：输入框在面板里，头部摘要实时跟随信号名。
/// 设置字段 <c>SignalName</c> 不变。
/// </summary>
public partial class SignalTriggerSettingsControl : TriggerEditorBase<SignalTriggerSettings>
{
    private readonly ISignalCatalog _catalog = IAppHost.GetService<ISignalCatalog>();

    public SignalTriggerSettingsControl()
    {
        InitializeComponent();
        NameBox.TextChanged += (_, _) => OnEdited();
    }

    private bool _loading;

    /// <summary>Settings 此时才可用；摘要与候选在这里初始化。</summary>
    protected override void OnSettingsAttached()
    {
        _loading = true;
        NameBox.ItemsSource = _catalog.KnownNames;
        NameBox.Text = Settings.SignalName;
        _loading = false;
        Card.Glyph = char.ConvertFromUtf32((int)FluentIconKind.DataUsageRegular);
        UpdateNote();
    }

    private void OnEdited()
    {
        if (_loading) return;
        Settings.SignalName = NameBox.Text ?? "";
        UpdateNote();
    }

    private void UpdateNote()
    {
        var name = Settings.SignalName;

        // 空名称是新建条目的常态：摘要保持中姓引导色，不标红制造焦虑。
        if (string.IsNullOrEmpty(name))
        {
            Card.Summary = Localization.SignalSummaryEmpty;
            Card.IsInvalid = false;
            Note.Set(null);
            return;
        }

        Card.Summary = string.Format(Localization.SignalSummaryFmt, name);
        if (name != name.Trim())
        {
            Card.IsInvalid = true;
            Note.Set(Localization.SignalWhitespaceWarn, NoteLevel.Warning);
            return;
        }

        Card.IsInvalid = false;
        var senders = _catalog.SendersOf(name, Settings);
        Note.Set(senders.Count > 0
            ? string.Format(Localization.SignalSendersFmt, string.Join(Localization.CronListJoiner, senders.Select(x => string.Format(Localization.SignalSenderQuoteFmt, x))))
            : Localization.SignalNoSenderWarn,
            senders.Count > 0 ? NoteLevel.Info : NoteLevel.Warning);
    }
}
