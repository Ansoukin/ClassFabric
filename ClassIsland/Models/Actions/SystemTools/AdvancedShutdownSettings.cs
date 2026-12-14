using System.Text.Json.Serialization;

namespace ClassIsland.Models.Actions.SystemTools;

/// <summary>
/// 高级计时关机行动设置。属性键名沿用社区插件原值。
/// </summary>
public class AdvancedShutdownSettings
{
    /// <summary>
    /// 初始倒计时分钟数，执行时不足 1 分钟按 1 分钟处理。
    /// </summary>
    [JsonPropertyName("minutes")]
    public int Minutes { get; set; } = 2;

    /// <summary>
    /// 倒计时结束且未进行任何操作时是否自动执行关机。
    /// 默认关闭：若用户未操作提示窗口，倒计时结束后将自动结束提示而不关机。
    /// </summary>
    [JsonPropertyName("autoShutdownOnNoResponse")]
    public bool AutoShutdownOnNoResponse { get; set; } = false;
}
