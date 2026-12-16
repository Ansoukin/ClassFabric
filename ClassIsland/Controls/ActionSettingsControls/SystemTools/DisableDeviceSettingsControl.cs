using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using ClassIsland.Assets.Localization.Controls.AutomationActions;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Models.Actions.SystemTools;

namespace ClassIsland.Controls.ActionSettingsControls.SystemTools;

public class DisableDeviceSettingsControl : ActionSettingsControlBase<DisableDeviceSettings>
{
    private readonly TextBox _deviceIdBox;
    private readonly CheckBox _notifyCheckBox;

    public DisableDeviceSettingsControl()
    {
        var panel = new StackPanel { Spacing = 10, Margin = new(10) };

        panel.Children.Add(new TextBlock
        {
            Text = Localization.DeviceIdLabel,
            Margin = new(0, 10, 0, 5)
        });

        _deviceIdBox = new TextBox
        {
            PlaceholderText = Localization.DeviceIdPlaceholder
        };
        panel.Children.Add(_deviceIdBox);

        panel.Children.Add(new TextBlock
        {
            Text = Localization.DeviceIdGuide,
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brushes.Gray,
            FontSize = 12,
            Margin = new(0, 10, 0, 0)
        });

        _notifyCheckBox = new CheckBox { Content = Localization.NotifyOnExecute };
        _notifyCheckBox.IsCheckedChanged += (_, _) => { Settings.NotifyOnExecute = _notifyCheckBox.IsChecked ?? false; };
        panel.Children.Add(_notifyCheckBox);

        Content = panel;
    }

    // 基类没有插件宿主里的 OnInitialized 钩子，改在挂到可视树时读取设置（此时 Settings 已就绪）。
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _notifyCheckBox.IsChecked = Settings.NotifyOnExecute;
        _deviceIdBox.Bind(TextBox.TextProperty, new Binding(nameof(Settings.DeviceId))
        {
            Source = Settings
        });
    }
}
