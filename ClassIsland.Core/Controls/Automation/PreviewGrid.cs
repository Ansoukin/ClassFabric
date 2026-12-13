using System;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace ClassIsland.Core.Controls.Automation;

/// <summary>
/// 预览网格：固定每行 3 列，装 <see cref="PreviewCard"/>。用法：
/// <code>
/// &lt;ci:PreviewGrid ItemsSource="{Binding Next}"&gt;
///   &lt;ci:PreviewGrid.ItemTemplate&gt;&lt;DataTemplate&gt;
///     &lt;ci:PreviewCard Caption="{Binding Date}" Value="{Binding Time}" Footnote="{Binding Relative}" IsPrimary="{Binding IsFirst}"/&gt;
///   &lt;/DataTemplate&gt;&lt;/ci:PreviewGrid.ItemTemplate&gt;
/// &lt;/ci:PreviewGrid&gt;
/// </code>
/// </summary>
/// <remarks>
/// 三列排布写在控件里而不是样式 Setter：AutomationStyles 里的 ItemsPanel 样式 Setter
/// 在 ItemsControl 派生类上实测不生效（ChipGroup 的 WrapPanel 同病）。
/// </remarks>
public class PreviewGrid : ItemsControl
{
    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(ItemsControl);

    public PreviewGrid()
    {
        // ItemsPanelTemplate 的 Content 必须是 XAML 编译产物，运行时塞裸控件实例会在
        // TemplateContent.Load 崩溃（ArgumentException: Unexpected content）；
        // 三列排布又不能走样式 Setter（AutomationStyles 里实测不生效），
        // 所以用运行时 XAML 加载器构造模板。
        ItemsPanel = (Avalonia.Markup.Xaml.Templates.ItemsPanelTemplate)AvaloniaRuntimeXamlLoader.Load("""
            <ItemsPanelTemplate xmlns="https://github.com/avaloniaui"
                                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <UniformGrid Columns="3"/>
            </ItemsPanelTemplate>
            """);
    }
}
