using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;

namespace ClassIsland.Core.Controls.Automation;

/// <summary>
/// 滑块 + 数字框，双向同步。拖动时只更新 <see cref="Value"/>，不重建控件。
/// </summary>
public class SliderBox : UserControl
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<SliderBox, double>(nameof(Value), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> MinimumProperty =
        AvaloniaProperty.Register<SliderBox, double>(nameof(Minimum), 0);

    public static readonly StyledProperty<double> MaximumProperty =
        AvaloniaProperty.Register<SliderBox, double>(nameof(Maximum), 100);

    public static readonly StyledProperty<string?> SuffixProperty =
        AvaloniaProperty.Register<SliderBox, string?>(nameof(Suffix), "%");

    public double Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public double Minimum
    {
        get => GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public double Maximum
    {
        get => GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public string? Suffix
    {
        get => GetValue(SuffixProperty);
        set => SetValue(SuffixProperty, value);
    }

    private readonly Slider _slider = new() { MinWidth = 160, VerticalAlignment = VerticalAlignment.Center };
    private readonly NumericUpDown _number = new() { MinWidth = 110, Increment = 1, FormatString = "0", VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _suffix = new() { VerticalAlignment = VerticalAlignment.Center };
    private bool _updating;

    static SliderBox()
    {
        ValueProperty.Changed.AddClassHandler<SliderBox>((x, _) => x.Pull());
        MinimumProperty.Changed.AddClassHandler<SliderBox>((x, _) => x.Pull());
        MaximumProperty.Changed.AddClassHandler<SliderBox>((x, _) => x.Pull());
        SuffixProperty.Changed.AddClassHandler<SliderBox>((x, _) => x._suffix.Text = x.Suffix);
    }

    public SliderBox()
    {
        _slider.ValueChanged += (_, e) =>
        {
            if (_updating) return;
            Push(e.NewValue);
        };
        _number.ValueChanged += (_, e) =>
        {
            if (_updating || e.NewValue is null) return;
            Push((double)e.NewValue.Value);
        };

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 8 };
        Grid.SetColumn(_number, 1);
        Grid.SetColumn(_suffix, 2);
        grid.Children.Add(_slider);
        grid.Children.Add(_number);
        grid.Children.Add(_suffix);
        Content = grid;
        _suffix.Text = Suffix;
        Pull();
    }

    private void Push(double v)
    {
        _updating = true;
        try
        {
            v = System.Math.Clamp(System.Math.Round(v), Minimum, Maximum);
            Value = v;
            _slider.Value = v;
            _number.Value = (decimal)v;
        }
        finally
        {
            _updating = false;
        }
    }

    private void Pull()
    {
        if (_updating) return;
        _updating = true;
        try
        {
            _slider.Minimum = Minimum;
            _slider.Maximum = Maximum;
            _number.Minimum = (decimal)Minimum;
            _number.Maximum = (decimal)Maximum;
            _slider.Value = Value;
            _number.Value = (decimal)Value;
        }
        finally
        {
            _updating = false;
        }
    }
}
