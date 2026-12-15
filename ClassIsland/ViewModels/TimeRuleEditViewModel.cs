using System;
using System.Collections.Generic;
using ClassIsland.Assets.Localization.Controls.ScheduleEditor;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ClassIsland.ViewModels;

public partial class TimeRuleEditViewModel : ObservableObject
{
    public static IReadOnlyList<string> WeekDayOptions =>
    [
        Localization.WeekDayShortSunday,
        Localization.WeekDayShortMonday,
        Localization.WeekDayShortTuesday,
        Localization.WeekDayShortWednesday,
        Localization.WeekDayShortThursday,
        Localization.WeekDayShortFriday,
        Localization.WeekDayShortSaturday
    ];

    public List<string> WeekCountDivOptions { get; set; } = [];
    
    public List<string> WeekCountDivTotalOptions { get; set; } = [];
    
    [ObservableProperty]
    private int _weekCountDivIndex;
    
    [ObservableProperty]
    private int _weekCountDivTotalIndex;

    [ObservableProperty] private DateTime _newDateTime = DateTime.Today;
}
