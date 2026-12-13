using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace ClassIsland.Core.Controls.Automation;

/// <summary>
/// 提示级别。
/// </summary>
public enum NoteLevel
{
    Info,
    Warning,
    Error
}

/// <summary>
/// 设置控件下方的一行说明。<see cref="Text"/> 为空时自动隐藏。
/// 样式见 <c>AutomationStyles.axaml</c>。
/// </summary>
public class InlineNote : TemplatedControl
{
    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<InlineNote, string?>(nameof(Text));

    public static readonly StyledProperty<NoteLevel> LevelProperty =
        AvaloniaProperty.Register<InlineNote, NoteLevel>(nameof(Level));

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public NoteLevel Level
    {
        get => GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    static InlineNote()
    {
        TextProperty.Changed.AddClassHandler<InlineNote>((x, _) => x.Refresh());
        LevelProperty.Changed.AddClassHandler<InlineNote>((x, _) => x.Refresh());
    }

    public InlineNote() => Refresh();

    /// <summary>
    /// 一次性设置文本和级别；文本为空时隐藏。
    /// </summary>
    public void Set(string? text, NoteLevel level = NoteLevel.Info)
    {
        Level = level;
        Text = text;
    }

    private void Refresh()
    {
        IsVisible = !string.IsNullOrEmpty(Text);
        PseudoClasses.Set(":warning", Level == NoteLevel.Warning);
        PseudoClasses.Set(":error", Level == NoteLevel.Error);
        // 读屏器：文字变化时礼貌播报
        Avalonia.Automation.AutomationProperties.SetLiveSetting(this, Avalonia.Automation.AutomationLiveSetting.Polite);
    }
}
