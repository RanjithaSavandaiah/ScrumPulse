namespace ScrumPulse.Infrastructure.Demo;

using ScrumPulse.Domain.Common;

/// <summary>
/// Dates of the sample data. Whenever the demo is opened, it is the seventh of the ten working days of the sprint, so it
/// tells the same story on a Monday and on a Friday.
/// </summary>
internal sealed class DemoCalendar
{
    public const int SprintDays = 10;
    public const int Today = 7;

    private const int StartOfWork = 9;
    private const int HoursOfWork = 8;

    private readonly DateTime _now;
    private readonly DateTime _today;

    public DemoCalendar(DateTime now)
    {
        _now = now;
        _today = now.Date;
        while (!WorkingHoursCalculator.IsWorkingDay(_today.DayOfWeek)) _today = _today.AddDays(-1);
    }

    /// <summary>A day of a sprint, from 1. Days before 1 and after 10 are outside of it, in the sprints next to it.</summary>
    public DateTime Day(int sprintsAgo, int day) => AddWorkingDays(_today, day - Today - sprintsAgo * SprintDays);

    /// <summary>A moment in the past, 3.5 is noon of the third day.</summary>
    public DateTime At(int sprintsAgo, double day)
    {
        var wholeDay = (int)Math.Floor(day);
        var moment = Day(sprintsAgo, wholeDay).AddHours(StartOfWork + (day - wholeDay) * HoursOfWork);
        return moment < _now ? moment : _now.AddMinutes(-5);
    }

    public DateTime HoursAgo(double hours) => _now.AddHours(-hours);

    /// <summary>In the form the reviews use, such as 2026-12.</summary>
    public string Month(int monthsAgo) => _now.AddDays(1 - _now.Day).AddMonths(-monthsAgo).ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The first day of that month, so it is never in the future.</summary>
    public DateTime Review(int monthsAgo) => _now.AddDays(1 - _now.Day).AddMonths(-monthsAgo);

    private static DateTime AddWorkingDays(DateTime day, int count)
    {
        for (var left = Math.Abs(count); left > 0;)
        {
            day = day.AddDays(Math.Sign(count));
            if (WorkingHoursCalculator.IsWorkingDay(day.DayOfWeek)) left--;
        }

        return day;
    }
}
