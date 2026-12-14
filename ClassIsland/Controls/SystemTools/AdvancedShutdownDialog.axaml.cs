using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using ClassIsland.Core.Controls;

namespace ClassIsland.Controls.SystemTools;

/// <summary>
/// 高级计时关机的倒计时对话框。采用无系统标题栏的 MyWindow 原生卡片外观，
/// 计划进行期间不允许用户手动关闭，最小化会立刻还原——避免「顺手一闭就当没看见」。
/// 各控件句柄由 AdvancedShutdownAction 通过下列属性取用。
/// </summary>
public partial class AdvancedShutdownDialog : MyWindow
{
    public AdvancedShutdownDialog()
    {
        InitializeComponent();

        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowStateProperty && WindowState == WindowState.Minimized)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    WindowState = WindowState.Normal;
                    Activate();
                    InvalidateVisual();
                }, DispatcherPriority.MaxValue);
            }
        };
    }

    public TextBlock? CountdownTextBlock => CountdownTextBlockElement;
    public TextBlock? DescriptionTextBlock => DescriptionTextBlockElement;
    public ProgressBar? CountdownProgressBar => CountdownProgressBarElement;
    public Button? ImmediateShutdownButton => ImmediateShutdownButtonElement;
    public Button? ReadButton => ReadButtonElement;
    public Button? CancelPlanButton => CancelPlanButtonElement;
    public Button? ExtendButton => ExtendButtonElement;

    private void HeaderArea_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }
}
