namespace ScrumPulse.Domain.Common;

using ScrumPulse.Domain.Entities;

/// <summary>Which public holidays somebody has, by the location they work at.</summary>
public sealed class HolidayCalendar(IReadOnlyList<PublicHoliday> holidays)
{
    public IReadOnlySet<DateOnly> DaysOffAt(string location) =>
        holidays.Where(holiday => holiday.AppliesTo(location)).Select(holiday => holiday.Date).ToHashSet();

    /// <summary>Days on which nobody works, because every one of these locations has a holiday.</summary>
    public IReadOnlySet<DateOnly> DaysOffAtAll(IEnumerable<string> locations)
    {
        var everybody = holidays.Where(holiday => holiday.Location.Length == 0).Select(holiday => holiday.Date).ToHashSet();
        var shared = locations.Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(DaysOffAt)
            .Aggregate((IEnumerable<DateOnly>?)null, (common, daysOff) => common is null ? daysOff : common.Intersect(daysOff));

        return shared?.ToHashSet() ?? everybody;
    }
}
