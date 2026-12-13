using System;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Styling;

namespace ClassIsland.Core.Controls.Automation;

/// <summary>
/// 胶囊选择组：自动换行的胶囊列表，用于“常用值”（单选）或“星期几”（多选，<c>SelectionMode="Multiple,Toggle"</c>）。
/// 条目需有 <c>Label</c> 属性作为显示文字。已内置胶囊主题与 WrapPanel。
/// </summary>
/// <remarks>
/// ListBox 默认把条目 ToString()，record 会显示成 "Chip { Value = … }"。
/// 在容器生成/复用时反射读取条目的 <c>Label</c> 属性填充显示文字，使用方无需再写 ItemTemplate；
/// 字符串条目直接显示原文。
/// </remarks>
public class ChipGroup : ListBox
{
    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(ListBox);

    public ChipGroup()
    {
        // 主题不能走样式 Setter 的 DynamicResource（求值时机早于资源就绪，实际不生效），
        // 在构造函数里挂动态资源引用，资源字典就绪后自动应用。
        this[!ThemeProperty] = new DynamicResourceExtension("ChipListBoxTheme");
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
    }

    /// <inheritdoc />
    protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey)
    {
        var listBoxItem = base.CreateContainerForItemOverride(item, index, recycleKey);
        if (item != null && listBoxItem is ListBoxItem lbi && (lbi.Content is string || lbi.Content is null))
        {
            lbi.Content = ReadLabel(item);
        }
        return listBoxItem;
    }

    /// <inheritdoc />
    protected override void PrepareContainerForItemOverride(Control container, object? item, int index)
    {
        base.PrepareContainerForItemOverride(container, item, index);
        // 容器回收复用时内容可能是上一个条目留下的，每次准备都按当前条目刷新。
        if (item != null && container is ListBoxItem listBoxItem && listBoxItem.Content is string)
        {
            listBoxItem.Content = ReadLabel(item);
        }
    }

    private static string? ReadLabel(object item)
    {
        if (item is string s) return s;
        return item.GetType().GetProperty("Label", BindingFlags.Public | BindingFlags.Instance)?.GetValue(item) as string;
    }
}
