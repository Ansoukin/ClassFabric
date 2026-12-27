using ClassIsland.Core.Abstractions.Services.NotificationProviders;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Icons;

namespace ClassIsland.Services.NotificationProviders;

/// <summary>
/// 拓展应用提醒提供方。已连接的外部拓展应用经 Fabric Bus 调用 <c>host.notify</c> 后，
/// 统一通过此提供方进入内部 <c>INotificationHostService</c> 排队渲染与播报。
/// </summary>
[NotificationProviderInfo("2C7F4D81-6A9B-4F0E-8B12-9A5E3C1D7F40", "拓展应用提醒",
    FluentIcons.PlugConnectedRegular, "显示已连接的受支持外部拓展应用发出的提醒。")]
[NotificationChannelInfo("A8E31C54-9D2B-47A1-B6E0-4F2C8D1A3B9E", "拓展应用",
    FluentIcons.PlugConnectedRegular, "已连接的拓展应用通用提醒通道")]
public class SuiteNotificationProvider : NotificationProviderBase
{
}
