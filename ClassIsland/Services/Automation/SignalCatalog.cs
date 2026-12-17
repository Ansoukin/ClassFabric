using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ClassIsland.Assets.Localization.Services.Automation;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Models.Automation.Triggers;

namespace ClassIsland.Services.Automation;

/// <inheritdoc />
public class SignalCatalog(IAutomationService automationService) : ISignalCatalog
{
    private const string TriggerId = "classisland.signal";
    private const string ActionId = "classisland.broadcastSignal";

    private IAutomationService AutomationService { get; } = automationService;

    /// <inheritdoc />
    public IReadOnlyList<string> KnownNames =>
        Enumerate().Select(x => x.Name).Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList();

    /// <inheritdoc />
    public IReadOnlyList<string> SendersOf(string name, object? except = null) =>
        Enumerate().Where(x => x.IsSender && x.Name == name && !ReferenceEquals(x.Settings, except))
            .Select(x => x.Owner).Distinct().ToList();

    /// <inheritdoc />
    public IReadOnlyList<string> ListenersOf(string name, object? except = null) =>
        Enumerate().Where(x => !x.IsSender && x.Name == name && !ReferenceEquals(x.Settings, except))
            .Select(x => x.Owner).Distinct().ToList();

    private record Entry(bool IsSender, string Name, string Owner, SignalTriggerSettings Settings);

    private IEnumerable<Entry> Enumerate()
    {
        foreach (var workflow in AutomationService.Workflows)
        {
            var owner = string.IsNullOrWhiteSpace(workflow.ActionSet.Name) ? Localization.SignalOwnerUnnamed : workflow.ActionSet.Name;
            foreach (var trigger in workflow.Triggers.Where(x => x.Id == TriggerId))
            {
                if (Resolve(trigger.Settings) is { } s)
                {
                    yield return new Entry(false, s.SignalName, owner, s);
                }
            }

            foreach (var item in workflow.ActionSet.ActionItems.Where(x => x.Id == ActionId))
            {
                if (Resolve(item.Settings) is { } s)
                {
                    yield return new Entry(true, s.SignalName, owner, s);
                }
            }
        }
    }

    /// <summary>
    /// 设置对象在尚未被设置控件加载前可能还是 <see cref="JsonElement"/>，这里只读解析，不回写。
    /// </summary>
    private static SignalTriggerSettings? Resolve(object? settings) => settings switch
    {
        SignalTriggerSettings s => s,
        JsonElement json => json.Deserialize<SignalTriggerSettings>(),
        _ => null
    };
}
