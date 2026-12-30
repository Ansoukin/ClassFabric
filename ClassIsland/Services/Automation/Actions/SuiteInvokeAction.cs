using System;
using System.Threading.Tasks;
using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Icons;
using ClassIsland.Models.Actions;
using ClassIsland.Services.Suite;
using ClassIsland.Suite.Protocol.Models;

namespace ClassIsland.Services.Automation.Actions;

[AutomationCategory("拓展应用")]
[ActionInfo("classisland.suite.invoke", "执行拓展应用操作", FluentIcons.PlugConnectedRegular, addDefaultToMenu: false)]
public class SuiteInvokeAction(ISuiteBusHostService suiteBusHostService) : ActionBase<SuiteInvokeActionSettings>
{
    protected override async Task OnInvoke()
    {
        await base.OnInvoke();

        var appId = Settings.AppId?.Trim();
        var actionId = Settings.ActionId?.Trim();
        if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(actionId))
        {
            throw new InvalidOperationException("请先指定拓展应用与要执行的操作。");
        }

        var argsJson = string.IsNullOrWhiteSpace(Settings.ArgsJson) ? null : Settings.ArgsJson.Trim();
        var request = new SuiteActionInvokeRequest(
            ActionId: actionId,
            ArgsJson: argsJson,
            IsRevert: false,
            TimeoutMs: Settings.TimeoutMs);

        var response = await suiteBusHostService.InvokePeerActionOrLaunchAsync(
            appId,
            request,
            Settings.AllowColdLaunch,
            InterruptCancellationToken);

        if (!response.Succeeded)
        {
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(response.Error)
                    ? $"执行拓展应用「{appId}」的操作「{actionId}」失败。"
                    : response.Error);
        }
    }

    protected override async Task OnRevert()
    {
        await base.OnRevert();

        var appId = Settings.AppId?.Trim();
        var actionId = Settings.ActionId?.Trim();
        if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(actionId))
        {
            return;
        }

        var argsJson = string.IsNullOrWhiteSpace(Settings.ArgsJson) ? null : Settings.ArgsJson.Trim();
        var request = new SuiteActionInvokeRequest(
            ActionId: actionId,
            ArgsJson: argsJson,
            IsRevert: true,
            TimeoutMs: Settings.TimeoutMs);

        // 撤回时仅通知当前在线的拓展应用，不主动冷拉起已退出的应用。
        var response = await suiteBusHostService.InvokePeerActionAsync(
            appId,
            request,
            InterruptCancellationToken);
        if (!response.Succeeded && !string.IsNullOrWhiteSpace(response.Error))
        {
            // 若对端已离线则不阻断宿主自动化恢复流程。
            var peers = suiteBusHostService.GetPeersSnapshot();
            var isOnline = false;
            foreach (var peer in peers)
            {
                if (string.Equals(peer.AppId, appId, StringComparison.OrdinalIgnoreCase) && peer.IsOnline)
                {
                    isOnline = true;
                    break;
                }
            }

            if (isOnline)
            {
                throw new InvalidOperationException(response.Error);
            }
        }
    }
}
