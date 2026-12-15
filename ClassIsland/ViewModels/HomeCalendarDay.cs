using System;
using System.Globalization;
using ClassIsland.Assets.Localization.Views.MainView;

namespace ClassIsland.ViewModels;

public sealed record HomeCalendarDay(DateTime Date, int LessonCount, bool IsToday, bool IsSelected)
{
    public int Day => Date.Day;
    public bool HasLessons => LessonCount > 0;
    public double DotOpacity => HasLessons ? 0.25 + 0.75 * Math.Min(LessonCount, 12) / 12.0 : 0;
    public string Description =>
        string.Format(CultureInfo.CurrentUICulture, Localization.CalendarDayDescriptionFmt, Date, LessonCount) +
        (IsToday ? Localization.CalendarDayTodaySuffix : "") +
        (IsSelected ? Localization.CalendarDaySelectedSuffix : "");
}
