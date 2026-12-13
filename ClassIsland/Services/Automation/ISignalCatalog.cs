using System.Collections.Generic;

namespace ClassIsland.Services.Automation;

/// <summary>
/// 查询当前配置里“广播信号”行动与“收到信号时”触发器之间的对应关系，仅用于设置界面的提示，不参与触发逻辑。
/// 名称比较与运行时一致（<c>SignalTrigger</c> 里是 <c>!=</c>：区分大小写，不去空格）。
/// </summary>
public interface ISignalCatalog
{
    /// <summary>
    /// 当前配置里出现过的全部信号名（去重，按出现顺序）。
    /// </summary>
    IReadOnlyList<string> KnownNames { get; }

    /// <summary>
    /// 会发出该信号的自动化名称（去重）。<paramref name="except"/> 是当前正在编辑的设置对象，计算时排除。
    /// </summary>
    IReadOnlyList<string> SendersOf(string name, object? except = null);

    /// <summary>
    /// 监听该信号的自动化名称（去重）。<paramref name="except"/> 同上。
    /// </summary>
    IReadOnlyList<string> ListenersOf(string name, object? except = null);
}
