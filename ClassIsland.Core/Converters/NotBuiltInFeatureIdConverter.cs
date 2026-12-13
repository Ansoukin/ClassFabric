using System;
using System.Globalization;
using System.Linq;
using Avalonia.Data.Converters;
using ClassIsland.Core.Models.Plugin;

namespace ClassIsland.Core.Converters;

/// <summary>
/// 插件 Id 转换为「不是 ClassFabric 原生功能」。
/// 命中 <see cref="BuiltInFeatureCatalog"/> 的社区版禁止安装/更新，市场卡片按钮据此隐藏。
/// </summary>
public class NotBuiltInFeatureIdConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is not string id || BuiltInFeatureCatalog.TryGetById(id) == null;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
