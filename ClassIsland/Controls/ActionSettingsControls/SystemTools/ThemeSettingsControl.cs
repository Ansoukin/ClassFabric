using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ClassIsland.Assets.Localization.Controls.AutomationActions;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Models.Actions.SystemTools;

namespace ClassIsland.Controls.ActionSettingsControls.SystemTools;

public class ThemeSettingsControl : ActionSettingsControlBase<ThemeSettings>
{
    private const string ThemeLight = "浅色";
    private const string ThemeDark = "深色";

    private readonly ComboBox _themeComboBox;
    private readonly CheckBox _notifyCheckBox;

    public ThemeSettingsControl()
    {
        var panel = new StackPanel { Spacing = 10, Margin = new(10) };

        panel.Children.Add(new TextBlock
        {
            Text = Localization.ThemeTitle,
            FontWeight = FontWeight.Bold,
            FontSize = 14
        });

        var comboPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };

        comboPanel.Children.Add(new TextBlock
        {
            Text = Localization.ThemeSelectLabel,
            VerticalAlignment = VerticalAlignment.Center
        });

        _themeComboBox = new ComboBox
        {
            Width = 100,
            Items =
            {
                new ComboBoxItem { Content = Localization.ThemeLight, Tag = ThemeLight },
                new ComboBoxItem { Content = Localization.ThemeDark, Tag = ThemeDark }
            }
        };

        _themeComboBox.SelectionChanged += (_, _) =>
        {
            Settings.Theme = (_themeComboBox.SelectedItem as ComboBoxItem)?.Tag as string ?? ThemeLight;
        };

        comboPanel.Children.Add(_themeComboBox);
        panel.Children.Add(comboPanel);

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
        _themeComboBox.SelectedIndex = Settings.Theme == ThemeDark ? 1 : 0;
    }
}
