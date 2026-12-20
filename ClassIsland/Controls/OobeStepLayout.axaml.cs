using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;

namespace ClassIsland.Controls;

public partial class OobeStepLayout : UserControl
{
    public static readonly StyledProperty<object?> VisualContentProperty =
        AvaloniaProperty.Register<OobeStepLayout, object?>(nameof(VisualContent));

    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<OobeStepLayout, string>(nameof(Title), "");

    public static readonly StyledProperty<string> DescriptionProperty =
        AvaloniaProperty.Register<OobeStepLayout, string>(nameof(Description), "");

    public static readonly StyledProperty<string> CaptionProperty =
        AvaloniaProperty.Register<OobeStepLayout, string>(nameof(Caption), "");

    public static readonly StyledProperty<object?> FormContentProperty =
        AvaloniaProperty.Register<OobeStepLayout, object?>(nameof(FormContent));

    public static readonly StyledProperty<object?> FooterContentProperty =
        AvaloniaProperty.Register<OobeStepLayout, object?>(nameof(FooterContent));

    public static readonly StyledProperty<object?> FooterLeftContentProperty =
        AvaloniaProperty.Register<OobeStepLayout, object?>(nameof(FooterLeftContent));

    public static readonly StyledProperty<bool> ShowBackButtonProperty =
        AvaloniaProperty.Register<OobeStepLayout, bool>(nameof(ShowBackButton), true);

    public static readonly StyledProperty<Thickness> StagePaddingProperty =
        AvaloniaProperty.Register<OobeStepLayout, Thickness>(nameof(StagePadding), new Thickness(24, 0, 24, 72));

    public static readonly StyledProperty<HorizontalAlignment> StageHorizontalAlignmentProperty =
        AvaloniaProperty.Register<OobeStepLayout, HorizontalAlignment>(nameof(StageHorizontalAlignment), HorizontalAlignment.Center);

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

    public OobeStepLayout()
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
