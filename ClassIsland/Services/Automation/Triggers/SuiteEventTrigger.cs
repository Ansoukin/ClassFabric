using System;
using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Icons;
using ClassIsland.Models.Automation.Triggers;
using ClassIsland.Services.Suite;

namespace ClassIsland.Services.Automation.Triggers;

[AutomationCategory("事件与集成")]
[TriggerInfo("classisland.suite.event", "当拓展应用发生事件时", FluentIcons.PlugConnectedRegular)]
public class SuiteEventTrigger(ISuiteBusHostService suiteBusHostService) : TriggerBase<SuiteEventTriggerSettings>
{
    public override void Loaded()
    {
        suiteBusHostService.AutomationEventReceived += OnAutomationEventReceived;
    }

    public override void UnLoaded()
    {
        suiteBusHostService.AutomationEventReceived -= OnAutomationEventReceived;
    }

    private void OnAutomationEventReceived(object? sender, SuiteAutomationEventReceivedArgs e)
    {
        var expectedEvent = Settings.EventId?.Trim();
        if (string.IsNullOrEmpty(expectedEvent))
        {
            return;
        }

        var expectedApp = Settings.AppId?.Trim();
        if (!string.IsNullOrEmpty(expectedApp) &&
            !string.Equals(expectedApp, e.AppId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!string.Equals(expectedEvent, e.EventId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        Trigger();
    }
}
