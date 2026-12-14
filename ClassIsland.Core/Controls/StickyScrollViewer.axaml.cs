using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data.Converters;
using Avalonia.Input;

namespace ClassIsland.Core.Controls;

/// <summary>
/// 粘滞滚动控件
/// </summary>
[TemplatePart(MainScrollViewerName, typeof(ScrollViewer))]
[TemplatePart(HeaderName, typeof(ContentPresenter))]
[PseudoClasses(":header-collapsed")]
public class StickyScrollViewer : ContentControl
{
    private const string MainScrollViewerName = "PART_MainScrollViewer";
    private const string HeaderName = "PART_Header";

    public static FuncValueConverter<Vector, Thickness> ScrollViewerOffsetToHeaderMarginConverter { get; } =
        new(x => new Thickness(0, -x.Y, 0, 0));
    
    public static FuncValueConverter<double, Thickness> DoubleToHeaderMarginConverter { get; } =
        new(x => new Thickness(0, -x, 0, 0));
    
    public static FuncValueConverter<double, GridLength> DoubleToGridLengthConverter { get; } =
        new(x => new GridLength(x, GridUnitType.Pixel));

    public static readonly AttachedProperty<double> HeaderFadingOpacityProperty =
        AvaloniaProperty.RegisterAttached<StickyScrollViewer, Control, double>("HeaderFadingOpacity", 1.0, inherits: true);

    public static void SetHeaderFadingOpacity(Control obj, double value) => obj.SetValue(HeaderFadingOpacityProperty, value);
    public static double GetHeaderFadingOpacity(Control obj) => obj.GetValue(HeaderFadingOpacityProperty);
    
    public static readonly StyledProperty<double> CollapsedHeightProperty = AvaloniaProperty.Register<StickyScrollViewer, double>(
        nameof(CollapsedHeight), 150);

    public double CollapsedHeight
    {
        get => GetValue(CollapsedHeightProperty);
        set => SetValue(CollapsedHeightProperty, value);
    }

    public static readonly StyledProperty<object?> HeaderContentProperty = AvaloniaProperty.Register<StickyScrollViewer, object?>(
        nameof(HeaderContent));

    public object? HeaderContent
    {
        get => GetValue(HeaderContentProperty);
        set => SetValue(HeaderContentProperty, value);
    }

    public static readonly StyledProperty<IDataTemplate?> HeaderTemplateProperty = AvaloniaProperty.Register<StickyScrollViewer, IDataTemplate?>(
        nameof(HeaderTemplate));
    
    public IDataTemplate? HeaderTemplate
    {
        get => GetValue(HeaderTemplateProperty);
        set => SetValue(HeaderTemplateProperty, value);
    }

    public static readonly StyledProperty<double> RealHeaderHeightProperty = AvaloniaProperty.Register<StickyScrollViewer, double>(
        nameof(RealHeaderHeight));

    public double RealHeaderHeight
    {
        get => GetValue(RealHeaderHeightProperty);
        set => SetValue(RealHeaderHeightProperty, value);
    }

    public static readonly StyledProperty<double> SpaceAreaHeightProperty = AvaloniaProperty.Register<StickyScrollViewer, double>(
        nameof(SpaceAreaHeight));

    public double SpaceAreaHeight
    {
        get => GetValue(SpaceAreaHeightProperty);
        set => SetValue(SpaceAreaHeightProperty, value);
    }

    private ScrollViewer? _mainScrollViewer;
    private ContentPresenter? _header;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        if (_mainScrollViewer != null)
        {
            _mainScrollViewer.ScrollChanged -= MainScrollViewerOnScrollChanged;
            _mainScrollViewer = null;
        }
        if (_header != null)
        {
            _header.SizeChanged -= HeaderOnSizeChanged;
            _header.PointerWheelChanged -= HeaderOnPointerWheelChanged;
            _header = null;
        }

        if (this.GetTemplateChildren().OfType<ScrollViewer>().FirstOrDefault(x => x.Name == MainScrollViewerName) is {} scrollViewer)
        {
            _mainScrollViewer = scrollViewer;
            _mainScrollViewer.ScrollChanged += MainScrollViewerOnScrollChanged;
        }
        if (this.GetTemplateChildren().OfType<ContentPresenter>().FirstOrDefault(x => x.Name == HeaderName) is {} header)
        {
            _header = header;
            _header.SizeChanged += HeaderOnSizeChanged;
            _header.PointerWheelChanged += HeaderOnPointerWheelChanged;
        }
        base.OnApplyTemplate(e);
    }

    private void HeaderOnPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (e.Handled || _mainScrollViewer?.Presenter is not InputElement presenter)
        {
            return;
        }

        // 头部与主滚动区是兄弟节点；在头部区域滚动鼠标滚轮时，转发给主滚动区的 ScrollContentPresenter。
        presenter.RaiseEvent(e);
    }

    private void HeaderOnSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        UpdateContent();
    }

    private void MainScrollViewerOnScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        UpdateContent();
    }

    private void UpdateContent()
    {
        if (_mainScrollViewer == null || _header == null)
        {
            return;
        }

        var fadeDistance = _header.Bounds.Height - CollapsedHeight;
        var collapsed = _header.Bounds.Height - _mainScrollViewer.Offset.Y < CollapsedHeight;
        RealHeaderHeight = collapsed
            ? Math.Max(0, fadeDistance)
            : _mainScrollViewer.Offset.Y;
        SpaceAreaHeight = Math.Max(0, fadeDistance);
        var fadeOpacity = collapsed
            ? 0
            : fadeDistance <= 0
                ? 1
                : 1 - Math.Pow(_mainScrollViewer.Offset.Y / fadeDistance, 3);
        SetHeaderFadingOpacity(this, fadeOpacity);
        PseudoClasses.Set(":header-collapsed", collapsed);
    }
}
