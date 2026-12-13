using Avalonia;
using Avalonia.Controls.Primitives;

namespace ClassIsland.Core.Controls.Automation;

/// <summary>
/// 卡片底栏：顶部分隔线 + 左侧操作区（<see cref="Leading"/>）+ 右侧信息区（<see cref="Trailing"/>）。
/// 例如左边“手动编辑表达式 / 撤销替换”，右边“表达式 + 复制”。
/// </summary>
public class CardFooter : TemplatedControl
{
    public static readonly StyledProperty<object?> LeadingProperty = AvaloniaProperty.Register<CardFooter, object?>(nameof(Leading));
    public static readonly StyledProperty<object?> TrailingProperty = AvaloniaProperty.Register<CardFooter, object?>(nameof(Trailing));

    /// <summary>左侧内容（通常是水平 StackPanel 里的几个 TransparentButton）。</summary>
    public object? Leading { get => GetValue(LeadingProperty); set => SetValue(LeadingProperty, value); }
    /// <summary>右侧内容。</summary>
    public object? Trailing { get => GetValue(TrailingProperty); set => SetValue(TrailingProperty, value); }
}
