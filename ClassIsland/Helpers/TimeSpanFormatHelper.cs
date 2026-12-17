using System;
using ClassIsland.Assets.Localization.Services.App;

namespace ClassIsland.Helpers;

public static class TimeSpanFormatHelper
{
    public static string Format(TimeSpan ts)
    {
        var r = "";
        var h = ts.TotalHours;
        var m = ts.Minutes;
        var s = ts.Seconds;

        if (h >= 1)
        {
            r += string.Format(Localization.DurationHoursFmt, Math.Floor(ts.TotalHours));
        }
        if (m >= 1)
        {
            if (s >= 1)
            {
                r += string.Format(Localization.DurationMinutesShortFmt, m);
            }
            else
            {
                r += string.Format(Localization.DurationMinutesFullFmt, m);
            }
        }
        if (s >= 1)
        {
            r += string.Format(Localization.DurationSecondsFmt, s);
        }

        return r.TrimEnd();
    }
}
