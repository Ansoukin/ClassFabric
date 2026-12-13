using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace ClassIsland.Core.Controls.Automation;

/// <summary>
/// 告示盒：一段说明文字 + 可选的操作按钮行（<see cref="Actions"/>）。用于“需要用户确认/知晓”的情况，
/// 例如“快捷配置无法表示当前内容，继续会改为…[保留表达式] [改用快捷配置]”。
/// 不带按钮的一句话提示请用 <see cref="InlineNote"/>。
/// </summary>
public class NoticeBox : TemplatedControl
{
    public static readonly StyledProperty<string?> TextProperty = AvaloniaProperty.Register<NoticeBox, string?>(nameof(Text));
    public static readonly StyledProperty<NoteLevel> LevelProperty = AvaloniaProperty.Register<NoticeBox, NoteLevel>(nameof(Level), NoteLevel.Warning);
    public static readonly StyledProperty<object?> ActionsProperty = AvaloniaProperty.Register<NoticeBox, object?>(nameof(Actions));

    /// <summary>说明文字。</summary>
    public string? Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
    /// <summary>级别，默认 Warning（黄底）。</summary>
    public NoteLevel Level { get => GetValue(LevelProperty); set => SetValue(LevelProperty, value); }
    /// <summary>按钮行内容（通常是水平 StackPanel，Spacing=6）。为空则不占位。</summary>
    public object? Actions { get => GetValue(ActionsProperty); set => SetValue(ActionsProperty, value); }

    static NoticeBox()
    {
        LevelProperty.Changed.AddClassHandler<NoticeBox>((x, _) =>
        {
            x.PseudoClasses.Set(":info", x.Level == NoteLevel.Info);
            x.PseudoClasses.Set(":warning", x.Level == NoteLevel.Warning);
            x.PseudoClasses.Set(":error", x.Level == NoteLevel.Error);
        });
    }

    public NoticeBox()
    {
        PseudoClasses.Set(":warning", true);
    }
}
