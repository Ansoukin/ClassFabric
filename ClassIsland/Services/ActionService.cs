using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Microsoft.Extensions.Logging;
using ClassIsland.Assets.Localization.Services.Automation;
using ClassIsland.Core.Abstractions.Services;
using System.Threading.Tasks;
using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Models.Automation;
using ClassIsland.Core.Icons;
using ClassIsland.Models.Actions;
using ClassIsland.Shared.Enums;
using ClassIsland.Shared.Models.Automation;
using static ClassIsland.Core.Abstractions.Services.IActionService;
namespace ClassIsland.Services;

/// <inheritdoc />
public class ActionService : IActionService
{
    public async Task InvokeActionSetAsync(ActionSet actionSet, bool isRevertable = true)
    {
        if (actionSet.Status == ActionSetStatus.Reverting)
            await InterruptActionSetAsync(actionSet);
        if (actionSet.IsWorking) return;

        MigrateActionSet(actionSet);

        Logger.LogTrace("触发行动组“{行动组}”。", actionSet.Name);
        actionSet.SetStartRunning(true);
        try
        {
            await ChangeableListForEachAsync(
                () => actionSet.ActionItems.Where(x => !x.IsRevertActionItem),
                async x =>
                {
                    await InvokeActionItemAsync(x, actionSet, isRevertable && actionSet.IsRevertEnabled);
                },
                actionSet.InterruptCts?.Token)
                .ConfigureAwait(false);
        }
        finally
        {
            actionSet.SetEndRunning(true);
        }
    }

    public async Task RevertActionSetAsync(ActionSet actionSet)
    {
        if (actionSet.Status == ActionSetStatus.Invoking)
            await InterruptActionSetAsync(actionSet);
        if (actionSet.IsWorking) return;

        MigrateActionSet(actionSet);

        Logger.LogTrace("恢复行动组“{行动组}”。", actionSet.Name);
        actionSet.SetStartRunning(false);
        try
        {
            await ChangeableListForEachAsync(
                () => actionSet.ActionItems.Where(x => x.IsRevertActionItem || x.IsRevertEnabled),
                async x =>
                {
                    if (x.IsRevertActionItem)
                        await InvokeActionItemAsync(x, actionSet, isRevertable: false);
                    else if (x.IsRevertEnabled)
                        await RevertActionItemAsync(x, actionSet);
                },
                actionSet.InterruptCts?.Token)
                .ConfigureAwait(false);
        }
        finally
        {
            actionSet.SetEndRunning(false);
        }
    }

    public async Task InterruptActionSetAsync(ActionSet actionSet)
    {
        Logger.LogInformation("中断运行行动组“{行动组}”。", actionSet.Name);
        try
        {
            if (actionSet.InterruptCts != null)
                await actionSet.InterruptCts.CancelAsync();
            if (actionSet.RunningTcs != null)
                await actionSet.RunningTcs.Task;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "中断运行行动组“{行动组}”时出现错误。", actionSet.Name);
        }
    }

    public async Task InvokeActionItemAsync(ActionItem actionItem, ActionSet actionSet, bool isRevertable = true)
    {
        if (actionSet.InterruptCts?.Token.IsCancellationRequested != false) return;
        var provider = ActionBase.GetInstance(actionItem);
        if (provider == null) return;
        if (!ActionInfos.TryGetValue(actionItem.Id, out var actionInfo)) return;

        MigrateActionItem(actionItem);

        var actionItemText = $"行动组“{actionSet.Name}”中的{(actionItem.IsRevertActionItem ? "恢复" : "")}行动项“{actionInfo.Name}”";
        Logger.LogTrace("触发{行动项}。", actionItemText);
        try
        {
            await provider.InvokeAsync(actionItem, actionSet, isRevertable && actionItem.IsRevertEnabled);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "触发{行动项}时出现错误。", actionItemText);
        }
    }

    public async Task RevertActionItemAsync(ActionItem actionItem, ActionSet actionSet)
    {
        if (actionItem.IsRevertActionItem || !actionItem.IsRevertEnabled ||
            actionSet.InterruptCts?.Token.IsCancellationRequested != false)
            return;
        var provider = ActionBase.GetInstance(actionItem);
        if (provider == null) return;
        if (!ActionInfos.TryGetValue(actionItem.Id, out var actionInfo) || !actionInfo.IsRevertable) return;

        MigrateActionItem(actionItem);

        var actionItemText = $"行动组“{actionSet.Name}”中的行动项“{actionInfo.Name}”";
        Logger.LogTrace("恢复{行动项}。", actionItemText);
        try
        {
            await provider.RevertAsync(actionItem, actionSet);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "恢复{行动项}时出现错误。", actionItemText);
        }
    }

    static async Task ChangeableListForEachAsync<TItem>(
        Func<IEnumerable<TItem>> listProvider,
        Func<TItem, Task> action,
        CancellationToken? cancellationToken = null) where TItem : notnull
    {
        if (cancellationToken?.IsCancellationRequested == true) return;
        var currentList = listProvider().ToList();

        var i = 0;
        while (true)
        {
            if (i >= currentList.Count) break;

            var item = currentList[i];
            await action(item);

            if (cancellationToken?.IsCancellationRequested == true) break;

            var newList = listProvider().ToList();
            if (newList.Count != currentList.Count || !newList.SequenceEqual(currentList))
            {
                currentList = newList;

                // 只在列表发生变化时才重新创建索引映射
                var itemIndexMap = currentList
                    .Select((listItem, index) => (listItem, index))
                    .ToDictionary(x => x.listItem, x => x.index);

                if (!itemIndexMap.TryGetValue(item, out var newIndex)) continue;
                i = newIndex + 1;
            }
            else
            {
                i++;
            }
        }
    }

    public void MigrateActionSet(ActionSet actionSet) { }

    public void MigrateActionItem(ActionItem actionItem) { }

    public void MigrateUnknownActionItem(ActionItem actionItem)
    {
        // 1.7.107.0
        // 迁移应用设置行动 classisland.settings
        {
            const string prefix = "classisland.settings.";
            if (actionItem.Id.StartsWith(prefix))
            {
                Logger.LogInformation("迁移行动项 {} 到新应用设置行动", actionItem.Id);

                var suffix = actionItem.Id[prefix.Length..];
                var processedName = $"{char.ToUpper(suffix[0])}{suffix[1..]}";

                actionItem.Id = "classisland.settings";

                var settings = new ModifyAppSettingsActionSettings { Name = processedName };
                if (actionItem.Settings is JsonElement jsonElement &&
                    jsonElement.TryGetProperty("Value", out var value))
                {
                    settings.Value = value.ToString();
                }
                actionItem.Settings = settings;
            }
        }
    }

    readonly ILogger<ActionService> Logger;

    /// <inheritdoc cref="IActionService" />
    public ActionService(ILogger<ActionService> logger)
    {
        Logger = logger;
        ActionMenuTree.Add(
            new ActionMenuTreeGroup(Localization.GroupAppSettings, "\uef27",
            SettingItem(Localization.ActionSelectAppSettingEllipsis, "\ue454", ""),
            SettingItem(Localization.ActionSettingComponentProfile, "\ue06f", "CurrentComponentConfig"),
            SettingItem(Localization.ActionSettingAppTheme, "\ue5cb", "Theme"),
            SettingItem(Localization.ActionSettingDockLocation, "\uf397", "WindowDockingLocation")
        ));


        ActionMenuTree.Add(
            new ActionMenuTreeGroup(Localization.GroupRun, "\uec2e",
            new ActionMenuTreeItem<RunActionSettings>("classisland.os.run", Localization.ActionRunApplication, "\uf4b1",
                s => s.RunType = RunActionSettings.RunActionRunType.Application),
            new ActionMenuTreeItem<RunActionSettings>("classisland.os.run",
                OperatingSystem.IsWindows() ? Localization.ActionRunCmd : Localization.ActionRunTerminal,
                "\ue508",
                s => s.RunType = RunActionSettings.RunActionRunType.Command),
            new ActionMenuTreeItem<RunActionSettings>("classisland.os.run", Localization.ActionRunFile, "\ue687",
                s => s.RunType = RunActionSettings.RunActionRunType.File),
            new ActionMenuTreeItem<RunActionSettings>("classisland.os.run", Localization.ActionRunFolder, "\ue875",
                s => s.RunType = RunActionSettings.RunActionRunType.Folder),
            new ActionMenuTreeItem<RunActionSettings>("classisland.os.run", Localization.ActionRunUrl, "\ue905",
                s => s.RunType = RunActionSettings.RunActionRunType.Url)
        ));

        ActionMenuTree.Add(
            new ActionMenuTreeGroup(Localization.GroupNotification, "\ue025",
            new ActionMenuTreeItem<NotificationActionSettings>("classisland.showNotification", Localization.ActionShowNotificationEllipsis, "\ue02f",
                s => s.IsWaitForCompleteEnabled = false),
            new ActionMenuTreeItem<NotificationActionSettings>("classisland.showNotification", Localization.ActionShowNotificationWaitEllipsis, "\ue02b",
                s => s.IsWaitForCompleteEnabled = true),
            new ActionMenuTreeItem<WeatherNotificationActionSettings>("classisland.notification.weather", Localization.ActionWeather3Day, "\ue4dc",
                s => s.NotificationKind = 0),
            new ActionMenuTreeItem<WeatherNotificationActionSettings>("classisland.notification.weather", Localization.ActionWeatherAlert, "\uf431",
                s => s.NotificationKind = 1),
            new ActionMenuTreeItem<WeatherNotificationActionSettings>("classisland.notification.weather", Localization.ActionWeatherHourly, "\uf357",
                s => s.NotificationKind = 2)
        ));

        ActionMenuTree.Add(
            new ActionMenuTreeGroup("ClassFabric", "\ue454",
            new ActionMenuTreeItem("classisland.app.quit", Localization.ActionAppQuit, "\ue0df"),
            new ActionMenuTreeItem("classisland.app.restart", Localization.ActionAppRestart, "\ue0bd")
        ));

        if (!OperatingSystem.IsAndroid())
        {
            ActionMenuTree.Add(
                new ActionMenuTreeGroup("拓展应用", FluentIcons.PlugConnectedRegular,
                SuiteItem("保存批注并清屏", FluentIcons.DeleteRegular, "inkglide.canvas.saveAndClear", "", false),
                SuiteItem("切换白板 / 批注模式", FluentIcons.EditRegular, "inkglide.toolbar.setMode", """{"mode":"Whiteboard"}""", true),
                SuiteItem("收纳 / 展开桌面悬浮条", FluentIcons.PanelSeparateWindowRegular, "inkglide.toolbar.setFolded", """{"folded":true}""", false),
                SuiteItem("一键开关视频展台", FluentIcons.ScreenshotRegular, "inkglide.booth.toggle", "", true),
                SuiteItem("执行课堂点名", FluentIcons.PeopleRegular, "inkglide.frandom.pick", """{"count":1}""", true),
                SuiteItem("执行奖池抽奖", FluentIcons.SparkleRegular, "inkglide.frandom.lottery", "", true),
                SuiteItem("切换点名名单 / 方案", FluentIcons.ArrowSwapRegular, "inkglide.frandom.switchProfile", """{"profile":""}""", false),
                SuiteItem("启动课堂倒计时", FluentIcons.TimerRegular, "inkglide.timer.start", """{"seconds":300}""", true),
                SuiteItem("打开手掌擦面积校准", FluentIcons.WandRegular, "inkglide.palm.calibrate", "", true),
                SuiteItem("执行自定义拓展应用操作...", FluentIcons.PlugConnectedRegular, "", "", true)
            ));
        }

        // 系统工具行动子树。这些行动都依赖 Windows 能力（模拟输入/系统命令/注册表），非 Windows 平台挂出来也无法执行，整棵跳过。
        // 条目名与图标沿用社区插件 SystemTools 的菜单结构，用过插件版的用户可以无缝对上。
        if (OperatingSystem.IsWindows())
        {
            ActionMenuTree.Add(
                new ActionMenuTreeGroup(Localization.GroupSystemTools, FluentIcons.AppsSettingsRegular,
                new ActionMenuTreeGroup(Localization.GroupSimulateInput, FluentIcons.KeyboardRegular,
                    new ActionMenuTreeItem("SystemTools.SimulateKeyboard", Localization.ActionSimulateKeyboard, FluentIcons.KeyboardLayoutFloatRegular),
                    new ActionMenuTreeItem("SystemTools.SimulateKeyCombination", Localization.ActionSimulateKeyCombo, FluentIcons.KeyboardLayoutSplitRegular),
                    new ActionMenuTreeItem("SystemTools.SimulateMouse", Localization.ActionSimulateMouse, FluentIcons.CursorClickRegular),
                    new ActionMenuTreeItem("SystemTools.TypeContent", Localization.ActionTypeContent, FluentIcons.ClipboardTextEditRegular),
                    new ActionMenuTreeItem("SystemTools.WindowOperation", Localization.ActionWindowOperation, FluentIcons.WindowMultipleSwapRegular),
                    new ActionMenuTreeGroup(Localization.GroupCommonKeys, FluentIcons.KeyboardRegular,
                        new ActionMenuTreeItem("SystemTools.AltF4", Localization.ActionKeyAltF4, FluentIcons.KeyboardRegular),
                        new ActionMenuTreeItem("SystemTools.AltTab", Localization.ActionKeyAltTab, FluentIcons.KeyboardRegular),
                        new ActionMenuTreeItem("SystemTools.CtrlZ", Localization.ActionKeyCtrlZ, FluentIcons.KeyboardRegular),
                        new ActionMenuTreeItem("SystemTools.EnterKey", Localization.ActionKeyEnter, FluentIcons.KeyboardRegular),
                        new ActionMenuTreeItem("SystemTools.EscKey", Localization.ActionKeyEsc, FluentIcons.KeyboardRegular),
                        new ActionMenuTreeItem("SystemTools.F11Key", Localization.ActionKeyF11, FluentIcons.KeyboardRegular))),
                new ActionMenuTreeGroup(Localization.GroupDisplaySettings, FluentIcons.TvRegular,
                    new ActionMenuTreeItem("SystemTools.CloneDisplay", Localization.ActionCloneDisplay, FluentIcons.DesktopArrowRightRegular),
                    new ActionMenuTreeItem("SystemTools.ExtendDisplay", Localization.ActionExtendDisplay, FluentIcons.DesktopSignalRegular),
                    new ActionMenuTreeItem("SystemTools.InternalDisplay", Localization.ActionInternalDisplay, FluentIcons.DesktopRegular),
                    new ActionMenuTreeItem("SystemTools.ExternalDisplay", Localization.ActionExternalDisplay, FluentIcons.DesktopMacRegular),
                    new ActionMenuTreeItem("SystemTools.BlackScreenHtml", Localization.ActionBlackScreenHtml, FluentIcons.DesktopOffRegular),
                    new ActionMenuTreeItem("SystemTools.ShowDesktop", Localization.ActionShowDesktop, FluentIcons.DesktopRegular),
                    new ActionMenuTreeItem("SystemTools.AdjustScreenBrightness", Localization.ActionAdjustBrightness, FluentIcons.WeatherSunnyFilled)),
                new ActionMenuTreeGroup(Localization.GroupPowerOptions, FluentIcons.PowerFilled,
                    new ActionMenuTreeItem("SystemTools.Shutdown", Localization.ActionShutdown, FluentIcons.ClockRegular),
                    new ActionMenuTreeItem("SystemTools.AdvancedShutdown", Localization.ActionAdvancedShutdown, FluentIcons.ClockSparkleRegular),
                    new ActionMenuTreeItem("SystemTools.CancelShutdown", Localization.ActionCancelShutdown, FluentIcons.ClockDismissRegular),
                    new ActionMenuTreeItem("SystemTools.LockScreen", Localization.ActionLockScreen, FluentIcons.LockClosedRegular),
                    new ActionMenuTreeItem("SystemTools.ImmediateRestart", Localization.ActionImmediateRestart, FluentIcons.ArrowCounterclockwiseRegular),
                    new ActionMenuTreeItem("SystemTools.ImmediateShutdown", Localization.ActionImmediateShutdown, FluentIcons.PowerRegular),
                    new ActionMenuTreeItem("SystemTools.Sleep", Localization.ActionSleepShort, FluentIcons.WeatherMoonRegular)),
                new ActionMenuTreeGroup(Localization.GroupFileOps, FluentIcons.DocumentToolboxRegular,
                    new ActionMenuTreeItem("SystemTools.Copy", Localization.ActionCopy, FluentIcons.DocumentCopyRegular),
                    new ActionMenuTreeItem("SystemTools.Move", Localization.ActionMove, FluentIcons.DocumentLandscapeSplitHintRegular),
                    new ActionMenuTreeItem("SystemTools.Delete", Localization.ActionDelete, FluentIcons.DeleteRegular)),
                new ActionMenuTreeGroup(Localization.GroupPersonalization, FluentIcons.WandRegular,
                    new ActionMenuTreeItem("SystemTools.ChangeWallpaper", Localization.ActionChangeWallpaper, FluentIcons.ImageArrowForwardRegular),
                    new ActionMenuTreeItem("SystemTools.SwitchTheme", Localization.ActionSwitchTheme, FluentIcons.WandRegular),
                    new ActionMenuTreeItem("SystemTools.SwitchSystemAccentColor", Localization.ActionSwitchAccentColor, FluentIcons.ColorFillRegular)),
                new ActionMenuTreeGroup(Localization.GroupUtilities, FluentIcons.CalendarSparkleRegular,
                    new ActionMenuTreeItem("SystemTools.KillProcess", Localization.ActionKillProcess, FluentIcons.ArrowExitFilled),
                    new ActionMenuTreeItem("SystemTools.ScreenShot", Localization.ActionScreenShot, FluentIcons.ScreenCutRegular),
                    new ActionMenuTreeItem("SystemTools.DisableDevice", Localization.ActionDisableDevice, FluentIcons.ArrowCircleDownRegular),
                    new ActionMenuTreeItem("SystemTools.EnableDevice", Localization.ActionEnableDevice, FluentIcons.ArrowCircleUpRegular)),
                new ActionMenuTreeGroup(Localization.GroupMediaTools, FluentIcons.CalendarPlayRegular,
                    new ActionMenuTreeItem("SystemTools.BackgroundPlayAudio", Localization.ActionBackgroundPlayAudio, FluentIcons.MusicNote2PlayRegular),
                    new ActionMenuTreeItem("SystemTools.SetVolume", Localization.ActionSetVolume, FluentIcons.SpeakerEditRegular))
            ));
        }

        return;

        static ActionMenuTreeItem<ModifyAppSettingsActionSettings> SettingItem(string displayName, string icon, string name) =>
            new("classisland.settings", displayName, icon, s => s.Name = name);

        static ActionMenuTreeItem<SuiteInvokeActionSettings> SuiteItem(
            string displayName,
            string icon,
            string actionId,
            string defaultArgsJson,
            bool allowColdLaunch) =>
            new("classisland.suite.invoke", displayName, icon, s =>
            {
                s.AppId = "inkglide";
                s.ActionId = actionId;
                s.ArgsJson = defaultArgsJson;
                s.AllowColdLaunch = allowColdLaunch;
            });
    }

    [Obsolete("注意！行动 v2 注册方法已过时，请参阅 ClassFabric 开发文档进行迁移。")]
    public void RegisterActionHandler(string id, Action<object, string> i2)
    {
        var i1 = ObsoleteActionHandlers[id].Item1;
        var i3 = ObsoleteActionHandlers[id].Item3;
        ObsoleteActionHandlers[id] = (i1, i2, i3);
    }

    [Obsolete("注意！行动 v2 注册方法已过时，请参阅 ClassFabric 开发文档进行迁移。")]
    public void RegisterRevertHandler(string id, Action<object, string> i3)
    {
        var i1 = ObsoleteActionHandlers[id].Item1;
        var i2 = ObsoleteActionHandlers[id].Item2;
        ObsoleteActionHandlers[id] = (i1, i2, i3);
    }
}
