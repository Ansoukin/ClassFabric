using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;

namespace ClassIsland.Controls.TriggerSettingsControls;

/// <summary>
/// 日期字段：CalendarDatePicker 选择月日。Month 为 0 基（与 ViewModel 的月份索引一致），Day 为 1 基。
/// 表达式不含年份：日历停在当前年份，选中的日期也用当前年合成；仅 2 月 29 日这种
/// 当年不存在的日期才落到最近的闰年，保证每年都能循环触发。
/// DateValue 类型与 CalendarDatePicker.SelectedDate（DateTime?）一致，
/// 用 DateTimeOffset 系类型会在绑定转换时抛 InvalidCastException。
/// </summary>
public partial class DateFieldControl : UserControl
{
    public static readonly StyledProperty<int> MonthProperty =
        AvaloniaProperty.Register<DateFieldControl, int>(nameof(Month), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<int> DayProperty =
        AvaloniaProperty.Register<DateFieldControl, int>(nameof(Day), 8, defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<DateTime?> DateValueProperty =
        AvaloniaProperty.Register<DateFieldControl, DateTime?>(nameof(DateValue), defaultBindingMode: BindingMode.TwoWay);

    /// <summary>月份索引 0-11。</summary>
    public int Month
    {
        get => GetValue(MonthProperty);
        set => SetValue(MonthProperty, value);
    }

    /// <summary>日期 1-31。</summary>
    public int Day
    {
        get => GetValue(DayProperty);
        set => SetValue(DayProperty, value);
    }

    /// <summary>CalendarDatePicker 的绑定面：月日按当前年份合成。</summary>
    public DateTime? DateValue
    {
        get => GetValue(DateValueProperty);
        set => SetValue(DateValueProperty, value);
    }

    /// <summary>把月日合成为具体日期：当年有这一天用当年，没有（2 月 29 日）用最近的闰年。</summary>
    private DateTime Compose(int year)
    {
        var month = Math.Clamp(Month, 0, 11) + 1;
        var day = Math.Clamp(Day, 1, 31);
        if (month == 2 && day == 29 && !DateTime.IsLeapYear(year))
            year = NextLeapYear(year);
        return new DateTime(year, month, day);
    }

    private static int NextLeapYear(int year)
    {
        for (var y = year + 1; ; y++)
            if (DateTime.IsLeapYear(y))
                return y;
    }

    public DateFieldControl()
    {
        InitializeComponent();
        // 未选择过时选择器显示空白；初始化到当前年份的月日。
        if (DateValue is null)
            DateValue = Compose(DateTime.Today.Year);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        // 选择器与 Month/Day 之间双向同步：优先处理来源属性，避免递归回写。
        if (change.Property == DateValueProperty)
        {
            var v = change.GetNewValue<DateTime?>();
            if (v is { } date && (date.Month - 1 != Month || date.Day != Day))
            {
                Month = date.Month - 1;
                Day = date.Day;
            }
            return;
        }
        if (change.Property == MonthProperty || change.Property == DayProperty)
        {
            var year = DateValue?.Year ?? DateTime.Today.Year;
            var expected = Compose(year);
            if (DateValue != expected)
                DateValue = expected;
        }
    }
}
