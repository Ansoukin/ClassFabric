using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Styling;
using ClassIsland.Core.Assets.Localization.Controls;

namespace ClassIsland.Core.Controls.Automation;

/// <summary>
/// 时长单位。
/// </summary>
public enum DurationUnit
{
    Seconds,
    Minutes,
    Hours
}

/// <summary>
/// 时长输入：数值 + 单位 + 常用值胶囊。
/// <para>
/// <see cref="Value"/> 以 <see cref="BaseUnit"/> 为单位（例如 BaseUnit=Seconds 时，用户输入“5 分钟”，Value 为 300）。
/// 输入框为空或不是数字时 Value 为 <see cref="double.NaN"/>，输入框保持原文；
/// 是否写回设置、是否报错由使用方决定（本控件不截断范围）。
/// </para>
/// </summary>
public class DurationBox : UserControl
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<DurationBox, double>(nameof(Value), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<DurationUnit> BaseUnitProperty =
        AvaloniaProperty.Register<DurationBox, DurationUnit>(nameof(BaseUnit), DurationUnit.Seconds);

    public double Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public DurationUnit BaseUnit
    {
        get => GetValue(BaseUnitProperty);
        set => SetValue(BaseUnitProperty, value);
    }

    /// <summary>
    /// 可选单位，按从小到大排列。默认：秒、分钟。
    /// </summary>
    public IReadOnlyList<DurationUnit> Units
    {
        get => _units;
        set
        {
            _units = value.Count == 0 ? [DurationUnit.Seconds] : value.OrderBy(x => x).ToArray();
            RebuildUnits();
        }
    }

    /// <summary>
    /// 常用值（以 <see cref="BaseUnit"/> 为单位）。点击即设置 Value 并自动选择合适的单位。
    /// </summary>
    public IReadOnlyList<double> Presets
    {
        get => _presets;
        set
        {
            _presets = value;
            RebuildPresets();
        }
    }

    private readonly NumericUpDown _number = new()
    {
        Minimum = 0,
        Maximum = 1_000_000,
        Increment = 1,
        MinWidth = 120,
        FormatString = "0.##",
        VerticalAlignment = VerticalAlignment.Center
    };

    private readonly ComboBox _unitBox = new() { MinWidth = 84, VerticalAlignment = VerticalAlignment.Center };
    private readonly ListBox _chips = new();
    private IReadOnlyList<DurationUnit> _units = [DurationUnit.Seconds, DurationUnit.Minutes];
    private IReadOnlyList<double> _presets = [];
    private DurationUnit _shownUnit = DurationUnit.Seconds;
    private bool _updating;

    static DurationBox()
    {
        ValueProperty.Changed.AddClassHandler<DurationBox>((x, _) => x.OnValueChangedExternally());
        BaseUnitProperty.Changed.AddClassHandler<DurationBox>((x, _) => x.OnValueChangedExternally());
    }

    public DurationBox()
    {
        if (Application.Current?.TryFindResource("ChipListBoxTheme", out var theme) == true && theme is ControlTheme t)
        {
            _chips.Theme = t;
        }

        _chips.SelectionMode = SelectionMode.Single;
        _chips.Margin = new Thickness(0, 6, 0, 0);
        _chips.IsVisible = false;

        _number.ValueChanged += (_, e) =>
        {
            if (_updating) return;
            Commit(e.NewValue is null ? double.NaN : (double)e.NewValue.Value, _shownUnit);
        };
        _unitBox.SelectionChanged += (_, _) =>
        {
            if (_updating || _unitBox.SelectedItem is not UnitItem u) return;
            _shownUnit = u.Unit;
            // 切换单位：保持数值不变，重新换算成基础单位
            Commit(_number.Value is null ? double.NaN : (double)_number.Value.Value, _shownUnit);
        };
        _chips.SelectionChanged += (_, _) =>
        {
            if (_updating || _chips.SelectedItem is not PresetItem p) return;
            Value = p.Value;
        };

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        row.Children.Add(_number);
        row.Children.Add(_unitBox);
        var root = new StackPanel();
        root.Children.Add(row);
        root.Children.Add(_chips);
        Content = root;

        RebuildUnits();
        RebuildPresets();
        OnValueChangedExternally();
    }

    private sealed record UnitItem(DurationUnit Unit)
    {
        public override string ToString() => Unit switch
        {
            DurationUnit.Seconds => Localization.DurationUnitSeconds,
            DurationUnit.Minutes => Localization.DurationUnitMinutes,
            _ => Localization.DurationUnitHours
        };
    }

    private sealed record PresetItem(double Value, string Label)
    {
        public override string ToString() => Label;
    }

    private static double Factor(DurationUnit unit) => unit switch
    {
        DurationUnit.Seconds => 1,
        DurationUnit.Minutes => 60,
        _ => 3600
    };

    private double ToBase(double shown, DurationUnit unit) => shown * Factor(unit) / Factor(BaseUnit);
    private double FromBase(double value, DurationUnit unit) => value * Factor(BaseUnit) / Factor(unit);

    private void Commit(double shown, DurationUnit unit)
    {
        _updating = true;
        try
        {
            Value = double.IsNaN(shown) ? double.NaN : ToBase(shown, unit);
            SyncChips();
        }
        finally
        {
            _updating = false;
        }
    }

    /// <summary>
    /// 外部修改 Value 时：自动选择能整除的最大单位，更新输入框与胶囊。
    /// </summary>
    private void OnValueChangedExternally()
    {
        if (_updating) return;
        _updating = true;
        try
        {
            var v = Value;
            if (double.IsNaN(v))
            {
                // 保持输入框原文
                return;
            }

            var unit = _units[0];
            if (v > 0)
            {
                foreach (var u in _units.Reverse())
                {
                    var shown = FromBase(v, u);
                    if (Math.Abs(shown - Math.Round(shown)) < 1e-9 && shown >= 1)
                    {
                        unit = u;
                        break;
                    }
                }
            }

            _shownUnit = unit;
            _unitBox.SelectedItem = _unitBox.Items.OfType<UnitItem>().FirstOrDefault(x => x.Unit == unit);
            _number.Value = (decimal)FromBase(v, unit);
            SyncChips();
        }
        finally
        {
            _updating = false;
        }
    }

    private void SyncChips()
    {
        var v = Value;
        _chips.SelectedItem = double.IsNaN(v)
            ? null
            : _chips.Items.OfType<PresetItem>().FirstOrDefault(x => Math.Abs(x.Value - v) < 1e-9);
    }

    private void RebuildUnits()
    {
        _updating = true;
        _unitBox.ItemsSource = _units.Select(x => new UnitItem(x)).ToList();
        _unitBox.IsVisible = _units.Count > 1;
        _updating = false;
        OnValueChangedExternally();
    }

    private void RebuildPresets()
    {
        _updating = true;
        _chips.ItemsSource = _presets.Select(p => new PresetItem(p, FormatPreset(p))).ToList();
        _chips.IsVisible = _presets.Count > 0;
        _updating = false;
        SyncChips();
    }

    private string FormatPreset(double baseValue)
    {
        var seconds = baseValue * Factor(BaseUnit);
        if (seconds >= 3600 && seconds % 3600 == 0) return string.Format(Localization.DurationFormatHoursFmt, seconds / 3600);
        if (seconds >= 60 && seconds % 60 == 0) return string.Format(Localization.DurationFormatMinutesFmt, seconds / 60);
        return string.Format(Localization.DurationFormatSecondsFmt, seconds);
    }
}
