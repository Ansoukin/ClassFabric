using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using ClassIsland.Assets.Localization.Controls.AutomationActions;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Models.Actions.SystemTools;

namespace ClassIsland.Controls.ActionSettingsControls.SystemTools;

/// <summary>
/// 调整屏幕亮度行动的设置界面。亮度输入与设置双向绑定。
/// </summary>
public class AdjustScreenBrightnessSettingsControl : ActionSettingsControlBase<AdjustScreenBrightnessSettings>
{
    private NumericUpDown _brightnessInput;
    private CheckBox _notifyCheckBox;

    public AdjustScreenBrightnessSettingsControl()
    {
        var panel = new StackPanel { Spacing = 10, Margin = new(10) };

        panel.Children.Add(new TextBlock
        {
            Text = Localization.BrightnessLabel,
            Margin = new(0, 0, 0, 5)
        });

        _brightnessInput = new NumericUpDown
        {
            Minimum = 0,
            Maximum = 100,
            Increment = 1,
            FormatString = "0",
            PlaceholderText = Localization.PercentInputPlaceholder
        };
        panel.Children.Add(_brightnessInput);

        panel.Children.Add(new TextBlock
        {
            Text = Localization.BrightnessScaleHint,
            Foreground = Brushes.Gray,
            FontSize = 12,
            Margin = new(0, 5, 0, 0)
        });

        panel.Children.Add(new TextBlock
        {
            Text = Localization.BrightnessWmiNote,
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brushes.Gray,
            FontSize = 11,
            Margin = new(0, 10, 0, 0)
        });

        _notifyCheckBox = new CheckBox { Content = Localization.NotifyOnExecute };
        _notifyCheckBox.IsCheckedChanged += (s, e) => { Settings.NotifyOnExecute = _notifyCheckBox.IsChecked ?? false; };
        panel.Children.Add(_notifyCheckBox);

        Content = panel;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _notifyCheckBox.IsChecked = Settings.NotifyOnExecute;

        _brightnessInput.Bind(NumericUpDown.ValueProperty, new Binding(nameof(Settings.BrightnessPercent))
        {
            Source = Settings,
            Mode = BindingMode.TwoWay
        });
    }
}
