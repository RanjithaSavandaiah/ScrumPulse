namespace ScrumPulse.Domain.Common;

/// <summary>Hours between two moments, without evenings, nights and weekends.</summary>
public static class WorkingHoursCalculator
{
    public const double DefaultDailyWorkingHours = 8.5;
    public static readonly TimeSpan DefaultWorkDayStart = new(9, 0, 0); // 9:00 AM

    public static double CalculateWorkingHours(
        DateTime startUtc,
        DateTime endUtc,
        double dailyWorkingHours = DefaultDailyWorkingHours)
    {
        if (endUtc <= startUtc) return 0.0;
        if (dailyWorkingHours <= 0) dailyWorkingHours = DefaultDailyWorkingHours;

        var workDayStart = DefaultWorkDayStart;
        var workDayEnd = workDayStart.Add(TimeSpan.FromHours(dailyWorkingHours));

        if (startUtc.Date == endUtc.Date)
        {
            if (!IsWorkingDay(startUtc.DayOfWeek)) return 0.0;

            var startTod = startUtc.TimeOfDay;
            var endTod = endUtc.TimeOfDay;

            var effectiveStart = startTod < workDayStart ? workDayStart : (startTod > workDayEnd ? workDayEnd : startTod);
            var effectiveEnd = endTod < workDayStart ? workDayStart : (endTod > workDayEnd ? workDayEnd : endTod);

            if (effectiveEnd <= effectiveStart) return 0.0;
            return Math.Round((effectiveEnd - effectiveStart).TotalHours, 1);
        }

        double totalHours = 0.0;

        if (IsWorkingDay(startUtc.DayOfWeek))
        {
            var startTod = startUtc.TimeOfDay;
            if (startTod < workDayEnd)
            {
                var effectiveStart = startTod < workDayStart ? workDayStart : startTod;
                totalHours += (workDayEnd - effectiveStart).TotalHours;
            }
        }

        var curDate = startUtc.Date.AddDays(1);
        while (curDate < endUtc.Date)
        {
            if (IsWorkingDay(curDate.DayOfWeek))
            {
                totalHours += dailyWorkingHours;
            }
            curDate = curDate.AddDays(1);
        }

        if (IsWorkingDay(endUtc.DayOfWeek))
        {
            var endTod = endUtc.TimeOfDay;
            if (endTod > workDayStart)
            {
                var effectiveEnd = endTod > workDayEnd ? workDayEnd : endTod;
                totalHours += (effectiveEnd - workDayStart).TotalHours;
            }
        }

        return Math.Round(Math.Max(0.0, totalHours), 1);
    }

    public static bool IsWorkingDay(DayOfWeek day) =>
        day != DayOfWeek.Saturday && day != DayOfWeek.Sunday;

    /// <summary>Weekdays from start to end, both included.</summary>
    /// <param name="daysOff">Public holidays, which do not count.</param>
    public static int CountWorkingDays(DateTime startDate, DateTime endDate, IReadOnlySet<DateOnly>? daysOff = null)
    {
        if (endDate.Date < startDate.Date)
        {
            return 0;
        }

        var workingDays = 0;

        for (var day = startDate.Date; day <= endDate.Date; day = day.AddDays(1))
        {
            if (IsWorkingDay(day.DayOfWeek) && daysOff?.Contains(DateOnly.FromDateTime(day)) != true)
            {
                workingDays++;
            }
        }

        return workingDays;
    }
}
