using System;
using System.Globalization;
using Avalonia.Data.Converters;
using ClassIsland.Assets.Localization.SettingsPage.Plugins;
using ClassIsland.Core.Models.Plugin;

namespace ClassIsland.Converters;

/// <summary>
/// 插件 Id 转启用开关的悬浮提示：与原生功能冲突的插件提示冲突原因，
/// 其余插件沿用原有的启用提示。冲突插件的开关同时被禁用（IsEnabled 走 NotBuiltInFeatureIdConverter）。
/// </summary>
public class BuiltInFeatureIdToToolTipConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string id && BuiltInFeatureCatalog.TryGetById(id) != null)
        {
            return Localization.BuiltInDisabledEnableBlockedToolTip;
        }
        return Localization.EnablePluginToolTip;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
