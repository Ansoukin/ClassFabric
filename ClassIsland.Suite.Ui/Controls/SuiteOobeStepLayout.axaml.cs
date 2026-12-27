using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;

namespace ClassIsland.Suite.Ui.Controls;

/// <summary>
/// 与宿主窗口解耦的共享 OOBE 双栏步骤布局（带错峰入场动画）。
/// </summary>
public partial class SuiteOobeStepLayout : UserControl
{
    public static readonly StyledProperty<object?> VisualContentProperty =
        AvaloniaProperty.Register<SuiteOobeStepLayout, object?>(nameof(VisualContent));

    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<SuiteOobeStepLayout, string>(nameof(Title), string.Empty);

    public static readonly StyledProperty<string> DescriptionProperty =
        AvaloniaProperty.Register<SuiteOobeStepLayout, string>(nameof(Description), string.Empty);

    public static readonly StyledProperty<string> CaptionProperty =
        AvaloniaProperty.Register<SuiteOobeStepLayout, string>(nameof(Caption), string.Empty);

    public static readonly StyledProperty<object?> FormContentProperty =
        AvaloniaProperty.Register<SuiteOobeStepLayout, object?>(nameof(FormContent));

    public static readonly StyledProperty<object?> FooterContentProperty =
        AvaloniaProperty.Register<SuiteOobeStepLayout, object?>(nameof(FooterContent));

    public static readonly StyledProperty<object?> FooterLeftContentProperty =
        AvaloniaProperty.Register<SuiteOobeStepLayout, object?>(nameof(FooterLeftContent));

    public static readonly StyledProperty<bool> ShowBackButtonProperty =
        AvaloniaProperty.Register<SuiteOobeStepLayout, bool>(nameof(ShowBackButton), true);

    public static readonly StyledProperty<ICommand?> BackCommandProperty =
        AvaloniaProperty.Register<SuiteOobeStepLayout, ICommand?>(nameof(BackCommand));

    public static readonly StyledProperty<string> BackButtonTextProperty =
        AvaloniaProperty.Register<SuiteOobeStepLayout, string>(nameof(BackButtonText), "上一步");

    public static readonly StyledProperty<Thickness> StagePaddingProperty =
        AvaloniaProperty.Register<SuiteOobeStepLayout, Thickness>(nameof(StagePadding), new Thickness(24, 0, 24, 72));

    public static readonly StyledProperty<HorizontalAlignment> StageHorizontalAlignmentProperty =
        AvaloniaProperty.Register<SuiteOobeStepLayout, HorizontalAlignment>(nameof(StageHorizontalAlignment), HorizontalAlignment.Center);

    public object? VisualContent
    {
        get => GetValue(VisualContentProperty);
        set => SetValue(VisualContentProperty, value);
    }

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public string Caption
    {
        get => GetValue(CaptionProperty);
        set => SetValue(CaptionProperty, value);
    }

    public object? FormContent
    {
        get => GetValue(FormContentProperty);
        set => SetValue(FormContentProperty, value);
    }

    public object? FooterContent
    {
        get => GetValue(FooterContentProperty);
        set => SetValue(FooterContentProperty, value);
    }

    public object? FooterLeftContent
    {
        get => GetValue(FooterLeftContentProperty);
        set => SetValue(FooterLeftContentProperty, value);
    }

    public bool ShowBackButton
    {
        get => GetValue(ShowBackButtonProperty);
        set => SetValue(ShowBackButtonProperty, value);
    }

    public ICommand? BackCommand
    {
        get => GetValue(BackCommandProperty);
        set => SetValue(BackCommandProperty, value);
    }

    public string BackButtonText
    {
        get => GetValue(BackButtonTextProperty);
        set => SetValue(BackButtonTextProperty, value);
    }

    public Thickness StagePadding
    {
        get => GetValue(StagePaddingProperty);
        set => SetValue(StagePaddingProperty, value);
    }

    public HorizontalAlignment StageHorizontalAlignment
    {
        get => GetValue(StageHorizontalAlignmentProperty);
        set => SetValue(StageHorizontalAlignmentProperty, value);
    }

    public SuiteOobeStepLayout()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == CaptionProperty && IsLoaded && !string.Equals(change.OldValue as string, change.NewValue as string))
        {
            CaptionText.Classes.Remove("pulse");
            CaptionText.Classes.Add("pulse");
        }
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        VisualStage.Classes.Add("enter");
        HeaderStage.Classes.Add("enter");
        FormStage.Classes.Add("enter");
        FooterStage.Classes.Add("enter");
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        VisualStage.Classes.Remove("enter");
        HeaderStage.Classes.Remove("enter");
        FormStage.Classes.Remove("enter");
        FooterStage.Classes.Remove("enter");
        CaptionText.Classes.Remove("pulse");
    }
}
