using System.Linq;
using Avalonia.Interactivity;
using ClassIsland.Assets.Localization.Controls.AutomationActions;
using ClassIsland.Core.Controls.Automation;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Models.Automation.Triggers;
using ClassIsland.Services.Automation;
using ClassIsland.Shared;

namespace ClassIsland.Controls.ActionSettingsControls;

/// <summary>
/// 广播信号：带候选的文本框 + 行下一句话（将触发哪些自动化）。设置类仍是 <see cref="SignalTriggerSettings"/>，字段不变。
/// </summary>
public partial class BroadcastSignalActionSettingsControl : ActionSettingsControlBase<SignalTriggerSettings>
{
    private readonly ISignalCatalog _catalog = IAppHost.GetService<ISignalCatalog>();
    private bool _loading;

    public BroadcastSignalActionSettingsControl()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        NameBox.TextChanged += (_, _) => OnEdited();
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        _loading = true;
        NameBox.ItemsSource = _catalog.KnownNames;
        NameBox.Text = Settings.SignalName;
        _loading = false;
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
        // 空名称是新建条目的常态：不打扰，等用户动手。
        if (string.IsNullOrEmpty(name))
        {
            Note.Set(null);
            return;
        }

        var listeners = _catalog.ListenersOf(name, Settings);
        Note.Set(listeners.Count > 0
            ? string.Format(Localization.BroadcastListenersFmt, string.Join(Localization.ListJoiner, listeners.Select(x => string.Format(Localization.BroadcastListenerQuoteFmt, x))))
            : Localization.BroadcastNoListenersWarn,
            listeners.Count > 0 ? NoteLevel.Info : NoteLevel.Warning);
    }
}
