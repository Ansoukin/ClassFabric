using Avalonia.Controls;
using Avalonia.Media;
using ClassIsland.Assets.Localization.Controls.AutomationActions;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Models.Actions.SystemTools;

namespace ClassIsland.Controls.ActionSettingsControls.SystemTools;

/// <summary>
/// 「窗口操作」行动设置控件。
/// </summary>
public class WindowOperationSettingsControl : ActionSettingsControlBase<WindowOperationSettings>
{
    private const string OpMaximize = "最大化";
    private const string OpMinimize = "最小化";
    private const string OpRestore = "向下还原";
    private const string OpClose = "关闭窗口";

    private CheckBox _notifyCheckBox;
    private ComboBox _operationComboBox;

    public WindowOperationSettingsControl()
    {
        var panel = new StackPanel { Spacing = 10, Margin = new(10) };

        panel.Children.Add(new TextBlock
        {
            Text = Localization.WindowOpPrompt,
            FontWeight = FontWeight.Bold,
            FontSize = 14
        });

        // 选项 Tag 与设置模型里的 Operation 键值一致，老用户配置直接命中。
        _operationComboBox = new ComboBox
        {
            Width = 150,
            Items =
            {
                new ComboBoxItem { Content = Localization.WindowOpMaximize, Tag = OpMaximize },
                new ComboBoxItem { Content = Localization.WindowOpMinimize, Tag = OpMinimize },
                new ComboBoxItem { Content = Localization.WindowOpRestore, Tag = OpRestore },
                new ComboBoxItem { Content = Localization.WindowOpClose, Tag = OpClose }
            }
        };

        _operationComboBox.SelectionChanged += (s, e) =>
        {
            Settings.Operation = (_operationComboBox.SelectedItem as ComboBoxItem)?.Tag as string ?? OpMaximize;
        };

        panel.Children.Add(_operationComboBox);
        _notifyCheckBox = new CheckBox { Content = Localization.NotifyOnExecute };
        _notifyCheckBox.IsCheckedChanged += (s, e) => { Settings.NotifyOnExecute = _notifyCheckBox.IsChecked ?? false; };
        panel.Children.Add(_notifyCheckBox);

        Content = panel;
    }

    protected override void OnInitialized()
    {
        base.OnInitialized();
        _notifyCheckBox.IsChecked = Settings.NotifyOnExecute;
        _operationComboBox.SelectedIndex = Settings.Operation switch
        {
            OpMinimize => 1,
            OpRestore => 2,
            OpClose => 3,
            _ => 0
        };
    }
}
