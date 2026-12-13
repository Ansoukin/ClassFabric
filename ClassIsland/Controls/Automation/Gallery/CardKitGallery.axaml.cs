using Avalonia.Controls;
using ClassIsland.Core.Controls.Automation;

namespace ClassIsland.Controls.Automation.Gallery;

/// <summary>卡片基建画廊。在 DevPortalWindow 里加一个 TabItem 放它即可。</summary>
public partial class CardKitGallery : UserControl
{
    public CardKitGallery()
    {
        InitializeComponent();
        DemoRow.Editor = new CardEditorRecipe();
        CustomRow.Editor = new CardEditorCustom();
        Chips.ItemsSource = new[] { new RecipeChip("10 秒", 10), new RecipeChip("1 分钟", 60), new RecipeChip("5 分钟", 300) };
        MultiChips.ItemsSource = new[] { new RecipeChip("一", 1), new RecipeChip("二", 2), new RecipeChip("三", 3), new RecipeChip("四", 4), new RecipeChip("五", 5) };
        PreviewDemo.ItemsSource = new[]
        {
            new RecipeOccurrence("今天", "10:05", "5 分钟后", true),
            new RecipeOccurrence("今天", "10:10", "10 分钟后", false),
            new RecipeOccurrence("今天", "10:15", "15 分钟后", false),
        };
    }
}
