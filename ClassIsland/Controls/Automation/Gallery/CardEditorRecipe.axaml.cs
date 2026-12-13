using Avalonia.Controls;
using Avalonia.Interactivity;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Controls.Automation;
using ClassIsland.Core.Icons;

namespace ClassIsland.Controls.Automation.Gallery;

/// <summary>展示用的假数据条目：ChipGroup 的条目只需要有 Label。</summary>
public record RecipeChip(string Label, int Value);

/// <summary>展示用的预览条目。</summary>
public record RecipeOccurrence(string Date, string Time, string Relative, bool IsFirst);

/// <summary>
/// 卡片编辑器“标准写法”示例（不接入任何设置类，只为展示排版和 <see cref="CardState"/> 的用法）。
/// 真实编辑器继承 TriggerEditorBase / ActionEditorBase 即可，其余写法与本示例相同。
/// </summary>
public partial class CardEditorRecipe : UserControl, ICardEditor
{
    public CardState Card { get; } = new();

    public CardEditorRecipe()
    {
        InitializeComponent();
        Card.Glyph = char.ConvertFromUtf32((int)FluentIconKind.ClockRegular);
        Presets.ItemsSource = new[] { new RecipeChip("1 分钟", 1), new RecipeChip("5 分钟", 5), new RecipeChip("15 分钟", 15) };
        Preview.ItemsSource = new[]
        {
            new RecipeOccurrence("今天", "10:05", "5 分钟后", true),
            new RecipeOccurrence("今天", "10:10", "10 分钟后", false),
            new RecipeOccurrence("今天", "10:15", "15 分钟后", false),
        };
        Number.ValueChanged += (_, _) => Refresh();
        Modes.SelectionChanged += (_, _) => Refresh();
        Presets.SelectionChanged += (_, _) =>
        {
            if (Presets.SelectedItem is RecipeChip c) Number.Value = c.Value;
        };
        Refresh();
    }

    private void Refresh()
    {
        var n = (int)(Number.Value ?? 0);
        var mode = Modes.SelectedIndex == 0 ? "倒计时" : "指定时刻";
        Card.Summary = $"{mode} · 每 {n} 分钟";
        Echo.Set($"每 {n} 分钟触发一次", "下一次：5 分钟后");
        Note.Set(n == 59 ? "59 分钟接近每小时一次。" : null, NoteLevel.Warning);
        Card.IsInvalid = false;
    }

    private void Dismiss_OnClick(object? s, RoutedEventArgs e) => Confirm.IsVisible = false;

    private void Revert_OnClick(object? s, RoutedEventArgs e) => Number.Value = 5;
}
