using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Icons;

namespace ClassIsland.Controls.Automation.Gallery;

/// <summary>
/// 自定义写法示例：自定义头部内容 + 不要宿主面板框，由编辑器自己的容器负责。
/// 仍然实现 ICardEditor，所以折叠、失败兜底、读屏名称都继续由宿主提供。
/// </summary>
public class CardEditorCustom : UserControl, ICardEditor
{
    public CardState Card { get; } = new();

    public CardEditorCustom()
    {
        Card.Glyph = char.ConvertFromUtf32((int)FluentIconKind.WrenchRegular);
        Card.Summary = "进阶示例 · 自定义头部和容器";        // 折叠态回退与读屏用，必须写
        Card.HeaderContent = new StackPanel                  // CUSTOM: 头部放多个小标签
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { new TextBlock { Text = "进阶示例" }, new TextBlock { Text = "· 2 个标签", Opacity = 0.6 } }
        };
        Card.Frameless = true;                               // CUSTOM: 自行绘制容器，不要宿主面板框
        Content = new Border                                 // CUSTOM: 自绘容器，颜色仍然用主题资源
        {
            Padding = new Avalonia.Thickness(12),
            CornerRadius = new Avalonia.CornerRadius(8),
            [!Border.BackgroundProperty] = new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension("ControlFillColorDefaultBrush"),
            Child = new TextBlock { Text = "这里完全由编辑器自己排版。", TextWrapping = Avalonia.Media.TextWrapping.Wrap }
        };
    }
}
