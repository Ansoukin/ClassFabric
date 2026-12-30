using System;
using System.Collections.Generic;
using System.Linq;
using ClassIsland.Core.Icons;
using ClassIsland.Suite.Protocol.Models;

namespace ClassIsland.Services.Suite;

public sealed record SuiteAppOption(string AppId, string DisplayLabel);

public sealed record SuiteEventPreset(
    string EventId,
    string DisplayName,
    string Description,
    string Glyph)
{
    // ChipGroup 读取 Label 属性作为胶囊文字。
    public string Label => DisplayName;
}

public sealed record SuiteStateValuePreset(string Value, string DisplayName);

public sealed record SuiteStatePreset(
    string StateKey,
    string DisplayName,
    IReadOnlyList<SuiteStateValuePreset> ValuePresets);

public sealed record SuiteActionPreset(
    string ActionId,
    string DisplayName,
    string Description,
    string DefaultArgsJson,
    bool DefaultColdLaunch,
    string Glyph,
    bool SupportsRevert)
{
    // ChipGroup 读取 Label 属性作为胶囊文字。
    public string Label => DisplayName;
}

public readonly record struct SuitePeerRuntimeStatus(
    string DisplayName,
    bool IsOnline,
    bool IsInstalled);

/// <summary>
/// 拓展应用自动化常用预设目录：为标准事件、状态键与操作能力提供面向普通用户的中文标签、图标与默认参数，
/// 同时允许自由填入其他拓展应用自定义的标识。
/// </summary>
public static class SuiteAutomationCatalog
{
    public const string OnlineStateKey = "suite.isOnline";

    public static readonly IReadOnlyList<SuiteEventPreset> StandardEvents =
    [
        new("inkglide.ppt.slideshow.entered", "PPT 开始放映", "PowerPoint 或 WPS 演示进入幻灯片放映时触发", FluentIcons.PlayRegular),
        new("inkglide.ppt.slideshow.exited", "PPT 结束放映", "幻灯片放映退出返回桌面或编辑界面时触发", FluentIcons.TvRegular),
        new("inkglide.whiteboard.entered", "进入全屏白板", "打开 InkGlide 自由白板画布时触发", FluentIcons.EditRegular),
        new("inkglide.whiteboard.exited", "退出全屏白板", "关闭自由白板返回桌面时触发", FluentIcons.DesktopRegular),
        new("inkglide.booth.entered", "打开视频展台", "进入视频展台画面时触发", FluentIcons.ScreenshotRegular),
        new("inkglide.booth.exited", "退出视频展台", "关闭视频展台返回时触发", FluentIcons.WindowRegular),
        new("inkglide.frandom.picked", "完成课堂点名", "FRandom 抽选出同学或奖项结果时触发", FluentIcons.PeopleRegular),
        new("inkglide.timer.finished", "课堂倒计时结束", "课堂计时器倒计时归零时触发", FluentIcons.TimerRegular)
    ];

    public static readonly IReadOnlyList<SuiteStatePreset> StandardStates =
    [
        new(OnlineStateKey, "拓展应用正在运行",
        [
            new("true", "已运行（联机）"),
            new("false", "未运行（离线）")
        ]),
        new("inkglide.mode", "当前工作模式",
        [
            new("Mouse", "鼠标模式"),
            new("Annotating", "桌面批注"),
            new("Whiteboard", "全屏白板"),
            new("Booth", "视频展台")
        ]),
        new("inkglide.ppt.isSlideshowActive", "是否正在 PPT 放映",
        [
            new("true", "正在放映"),
            new("false", "未放映")
        ]),
        new("inkglide.frandom.isOpen", "点名窗口是否打开",
        [
            new("true", "已打开"),
            new("false", "未打开")
        ])
    ];

    public static readonly IReadOnlyList<SuiteActionPreset> StandardActions =
    [
        new("inkglide.canvas.saveAndClear", "保存批注并清屏", "保存当前屏幕批注并清空画布，适合下课后自动清理黑板。", "", false, FluentIcons.DeleteRegular, false),
        new("inkglide.toolbar.setMode", "切换模式 / 主栏", "切换 InkGlide 的工作模式或桌面主栏形态。", """{"mode":"Whiteboard"}""", true, FluentIcons.EditRegular, true),
        new("inkglide.toolbar.setFolded", "收纳 / 展开悬浮条", "将桌面批注悬浮条收纳到屏幕边缘或重新展开。", """{"folded":true}""", false, FluentIcons.PanelSeparateWindowRegular, true),
        new("inkglide.booth.toggle", "开关视频展台", "直接打开或退出视频展台画面。", "", true, FluentIcons.ScreenshotRegular, true),
        new("inkglide.frandom.pick", "课堂点名", "按指定人数快速抽选同学。", """{"count":1}""", true, FluentIcons.PeopleRegular, false),
        new("inkglide.frandom.lottery", "奖池抽奖", "打开并执行当前奖池抽奖。", "", true, FluentIcons.SparkleRegular, false),
        new("inkglide.frandom.switchProfile", "切换点名方案", "按名称切换班级名册或课堂编排方案。", """{"profile":""}""", false, FluentIcons.ArrowSwapRegular, false),
        new("inkglide.timer.start", "启动倒计时", "启动指定时长的课堂倒计时。", """{"seconds":300}""", true, FluentIcons.TimerRegular, true),
        new("inkglide.palm.calibrate", "手掌擦校准", "打开大屏物理手掌擦除面积校准界面。", "", true, FluentIcons.WandRegular, false)
    ];

    public static IReadOnlyList<SuiteAppOption> BuildAppOptions(
        ISuiteBusHostService? hostService,
        bool includeAnyOption,
        string? currentAppId = null)
    {
        var list = new List<SuiteAppOption>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (includeAnyOption)
        {
            list.Add(new SuiteAppOption(string.Empty, "任意已连接的拓展应用"));
            seen.Add(string.Empty);
        }

        if (hostService is not null)
        {
            foreach (var peer in hostService.GetPeersSnapshot())
            {
                if (seen.Add(peer.AppId))
                {
                    var name = string.IsNullOrWhiteSpace(peer.DisplayName) ? peer.AppId : peer.DisplayName;
                    var suffix = peer.IsOnline ? "（在线）" : (peer.IsInstalled ? "（已安装）" : string.Empty);
                    list.Add(new SuiteAppOption(peer.AppId, $"{name}{suffix}"));
                }
            }

            foreach (var entry in hostService.GetRegistryEntriesSnapshot())
            {
                if (seen.Add(entry.AppId))
                {
                    var name = string.IsNullOrWhiteSpace(entry.DisplayName) ? entry.AppId : entry.DisplayName;
                    list.Add(new SuiteAppOption(entry.AppId, name));
                }
            }
        }

        if (seen.Add("inkglide"))
        {
            list.Add(new SuiteAppOption("inkglide", "InkGlide"));
        }

        if (!string.IsNullOrWhiteSpace(currentAppId) && seen.Add(currentAppId))
        {
            list.Add(new SuiteAppOption(currentAppId, currentAppId));
        }

        return list;
    }

    public static IReadOnlyList<SuiteActionPreset> BuildActionOptions(
        ISuiteBusHostService? hostService,
        string? appId,
        string? currentActionId = null)
    {
        var result = new List<SuiteActionPreset>(StandardActions);
        var seen = new HashSet<string>(result.Select(a => a.ActionId), StringComparer.OrdinalIgnoreCase);

        if (hostService is not null && !string.IsNullOrWhiteSpace(appId))
        {
            foreach (var cap in hostService.GetPeerCapabilities(appId))
            {
                if (!seen.Add(cap.Id))
                {
                    continue;
                }

                var title = cap.LocalizedTitle.TryGetValue("zh-Hans", out var zh) && !string.IsNullOrWhiteSpace(zh)
                    ? zh
                    : (cap.LocalizedTitle.Values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? cap.Id);
                result.Add(new SuiteActionPreset(
                    cap.Id,
                    title,
                    $"由拓展应用注册的操作能力（{cap.Id}）",
                    string.Empty,
                    cap.SupportsColdLaunch,
                    FluentIcons.PlugConnectedRegular,
                    false));
            }
        }

        if (!string.IsNullOrWhiteSpace(currentActionId) && seen.Add(currentActionId))
        {
            result.Add(new SuiteActionPreset(
                currentActionId,
                currentActionId,
                "自定义拓展应用操作",
                string.Empty,
                false,
                FluentIcons.CodeRegular,
                false));
        }

        return result;
    }

    public static SuiteEventPreset? FindEventPreset(string? eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId))
        {
            return null;
        }

        return StandardEvents.FirstOrDefault(e =>
            string.Equals(e.EventId, eventId.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public static SuiteActionPreset? FindActionPreset(string? actionId)
    {
        if (string.IsNullOrWhiteSpace(actionId))
        {
            return null;
        }

        return StandardActions.FirstOrDefault(a =>
            string.Equals(a.ActionId, actionId.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public static string GetEventDisplayName(string? eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId))
        {
            return string.Empty;
        }

        return FindEventPreset(eventId)?.DisplayName ?? eventId;
    }

    public static string GetAppDisplayName(ISuiteBusHostService? hostService, string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId))
        {
            return "任意应用";
        }

        return GetPeerRuntimeStatus(hostService, appId).DisplayName;
    }

    public static SuitePeerRuntimeStatus GetPeerRuntimeStatus(ISuiteBusHostService? hostService, string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId))
        {
            return new SuitePeerRuntimeStatus("任意应用", IsOnline: false, IsInstalled: true);
        }

        if (hostService is not null)
        {
            var peer = hostService.GetPeersSnapshot()
                .FirstOrDefault(p => string.Equals(p.AppId, appId, StringComparison.OrdinalIgnoreCase));
            if (peer is not null)
            {
                var name = string.IsNullOrWhiteSpace(peer.DisplayName) ? peer.AppId : peer.DisplayName;
                return new SuitePeerRuntimeStatus(name, peer.IsOnline, peer.IsInstalled || peer.IsOnline);
            }

            if (hostService.TryGetRegistryEntry(appId, out var entry) && entry is not null)
            {
                var name = string.IsNullOrWhiteSpace(entry.DisplayName) ? entry.AppId : entry.DisplayName;
                return new SuitePeerRuntimeStatus(name, IsOnline: false, IsInstalled: true);
            }
        }

        var fallbackName = string.Equals(appId, "inkglide", StringComparison.OrdinalIgnoreCase) ? "InkGlide" : appId;
        return new SuitePeerRuntimeStatus(fallbackName, IsOnline: false, IsInstalled: false);
    }

    public static bool IsStandardDefaultArgs(string? argsJson)
    {
        if (string.IsNullOrWhiteSpace(argsJson))
        {
            return true;
        }

        return StandardActions.Any(a => string.Equals(a.DefaultArgsJson, argsJson.Trim(), StringComparison.Ordinal));
    }

    public static string FormatDuration(int totalSeconds)
    {
        if (totalSeconds <= 0) return "0 秒";
        var hours = totalSeconds / 3600;
        var minutes = totalSeconds % 3600 / 60;
        var seconds = totalSeconds % 60;

        if (hours > 0 && minutes == 0 && seconds == 0) return $"{hours} 小时";
        if (hours > 0 && seconds == 0) return $"{hours} 小时 {minutes} 分钟";
        if (hours > 0) return $"{hours} 小时 {minutes} 分 {seconds} 秒";
        if (minutes > 0 && seconds == 0) return $"{minutes} 分钟";
        if (minutes > 0) return $"{minutes} 分 {seconds} 秒";
        return $"{seconds} 秒";
    }
}
