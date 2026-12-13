using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace ClassIsland.Core.Controls.Automation;

/// <summary>
/// 预览小卡：上小字（日期/标签）、中大字（时间/数值）、下小字（相对描述）。
/// 放在 <see cref="PreviewGrid"/> 里表示“接下来会发生什么”。<see cref="IsPrimary"/> 用强调色描边标出最近的一项。
/// </summary>
public class PreviewCard : TemplatedControl
{
    public static readonly StyledProperty<string?> CaptionProperty = AvaloniaProperty.Register<PreviewCard, string?>(nameof(Caption));
    public static readonly StyledProperty<string?> ValueProperty = AvaloniaProperty.Register<PreviewCard, string?>(nameof(Value));
    public static readonly StyledProperty<string?> FootnoteProperty = AvaloniaProperty.Register<PreviewCard, string?>(nameof(Footnote));
    public static readonly StyledProperty<bool> IsPrimaryProperty = AvaloniaProperty.Register<PreviewCard, bool>(nameof(IsPrimary));

    /// <summary>上方小字。</summary>
    public string? Caption { get => GetValue(CaptionProperty); set => SetValue(CaptionProperty, value); }
    /// <summary>中间大字。</summary>
    public string? Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    /// <summary>下方小字。</summary>
    public string? Footnote { get => GetValue(FootnoteProperty); set => SetValue(FootnoteProperty, value); }
    /// <summary>是否强调（强调色描边）。</summary>
    public bool IsPrimary { get => GetValue(IsPrimaryProperty); set => SetValue(IsPrimaryProperty, value); }

    static PreviewCard()
    {
        IsPrimaryProperty.Changed.AddClassHandler<PreviewCard>((x, _) => x.PseudoClasses.Set(":primary", x.IsPrimary));
    }
}
