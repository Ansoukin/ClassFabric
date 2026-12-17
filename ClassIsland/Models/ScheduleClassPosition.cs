using System;
using ClassIsland.Assets.Localization.Controls.ScheduleEditor;

namespace ClassIsland.Models;

public record ScheduleClassPosition(DateTime Date, int Index)
{
    public static readonly ScheduleClassPosition Zero = new(DateTime.MinValue, -1);

    public override string ToString()
    {
        return string.Format(Localization.ScheduleClassPositionFmt, $"{Date:yy/MM/dd ddd}", Index + 1);
    }
}
