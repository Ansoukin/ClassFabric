using System.Collections.Generic;
using System.Linq;

namespace ClassIsland.Core.Models.Plugin;

/// <summary>
/// 随应用分发的原生功能清单。原社区插件已并入本应用（PixelFlow/FancyAnima 为整体移植，
/// SystemTools/CIAdvanced 为部分吸纳），社区版与这些功能冲突时双份运行或重复注册组件，
/// 此清单是市场守卫与启动禁用的唯一依据。
/// </summary>
/// <param name="Id">社区版插件清单里的 Id，用于市场守卫与已装插件的冲突判断</param>
/// <param name="Name">面向用户的显示名</param>
/// <param name="Version">内置版对应的上游版本号，冲突警告文案里显示</param>
/// <param name="SettingsNavigationId">内置功能的设置页 Id；null 表示无对应入口</param>
public record BuiltInFeature(string Id, string Name, string Version, string? SettingsNavigationId);

public static class BuiltInFeatureCatalog
{
    public static readonly IReadOnlyList<BuiltInFeature> Features =
    [
        new("gordon.ultracode", "像素流动", "1.1.0.0", "classisland.themes"),
        new("FancyAnima", "FancyAnima（涟漪特效）", "1.0.2.0", "window"),
        new("SystemTools", "系统工具（SystemTools）", "1.0.0.0", "automation"),
        new("LiuYan_xwx.CIAdvanced", "CIAdvanced", "0.2.0", "debug")
    ];

    public static BuiltInFeature? TryGetById(string id) =>
        Features.FirstOrDefault(x => x.Id == id);
}
