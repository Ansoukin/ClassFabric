using System;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Styling;

namespace ClassIsland.Core.Controls.Automation;

/// <summary>
/// 模式条：等宽一行的选项卡，用于卡片里的“模式”切换（分钟 / 每小时 / 每天…）。
/// 子项写 <c>&lt;TabStripItem&gt;&lt;ci:AnimatedIconButton Glyph=… Text=… Classes="display-role" IsKeepingExpanded="True"/&gt;&lt;/TabStripItem&gt;</c>。
/// 已内置主题、紧凑样式与等宽排布。
/// </summary>
public class ModeStrip : TabStrip
{
    public ModeStrip()
    {
        Classes.Add("compact");
        // 主题不能走样式 Setter 的 DynamicResource（求值时机早于资源就绪，实际不生效），
        // 在构造函数里挂动态资源引用。
        this[!ThemeProperty] = new DynamicResourceExtension("TabStripStyle");
        // 等宽单行排布同理：样式 Setter 不可靠，ItemsPanelTemplate 走运行时 XAML 构造。
        ItemsPanel = (Avalonia.Markup.Xaml.Templates.ItemsPanelTemplate)AvaloniaRuntimeXamlLoader.Load("""
            <ItemsPanelTemplate xmlns="https://github.com/avaloniaui"
                                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <UniformGrid Rows="1"/>
            </ItemsPanelTemplate>
            """);
    }

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(TabStrip);
}
