using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace ClassIsland.Core.Controls.Automation;

/// <summary>
/// 卡片面板第一行：粗体“回声”（例如“每周一、周三 08:00 触发”）+ 次要色说明。
/// <see cref="Level"/> 为 <see cref="NoteLevel.Error"/> 时标题改为错误色。
/// </summary>
public class EchoBlock : TemplatedControl
{
    public static readonly StyledProperty<string?> HeadlineProperty =
        AvaloniaProperty.Register<EchoBlock, string?>(nameof(Headline));

    public static readonly StyledProperty<string?> DetailProperty =
        AvaloniaProperty.Register<EchoBlock, string?>(nameof(Detail));

    public static readonly StyledProperty<NoteLevel> LevelProperty =
        AvaloniaProperty.Register<EchoBlock, NoteLevel>(nameof(Level));

    public string? Headline
    {
        get => GetValue(HeadlineProperty);
        set => SetValue(HeadlineProperty, value);
    }

    public string? Detail
    {
        get => GetValue(DetailProperty);
        set => SetValue(DetailProperty, value);
    }

    public NoteLevel Level
    {
        get => GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    static EchoBlock()
    {
        LevelProperty.Changed.AddClassHandler<EchoBlock>((x, _) => x.PseudoClasses.Set(":error", x.Level == NoteLevel.Error));
    }

    public EchoBlock()
    {
        Avalonia.Automation.AutomationProperties.SetLiveSetting(this, Avalonia.Automation.AutomationLiveSetting.Polite);
    }

    /// <summary>
    /// 一次性设置回声。
    /// </summary>
    public void Set(string? headline, string? detail = null, NoteLevel level = NoteLevel.Info)
    {
        Headline = headline;
        Detail = detail;
        Level = level;
    }
}
