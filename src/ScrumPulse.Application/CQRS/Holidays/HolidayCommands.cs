namespace ScrumPulse.Application.CQRS.Holidays;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Entities;

public static class HolidayQueries
{
    public static async Task<HolidayCalendar> LoadHolidayCalendarAsync(this IAppDbContext dbContext, CancellationToken cancellationToken) =>
        new(await dbContext.PublicHolidays.AsNoTracking().ToListAsync(cancellationToken));

    internal static PublicHolidayDto ToDto(this PublicHoliday holiday) => new(holiday.Id, holiday.Date, holiday.Name, holiday.Location);
}

public record GetHolidaysQuery : IQuery<IReadOnlyList<PublicHolidayDto>>;

public class GetHolidaysQueryHandler(IAppDbContext dbContext) : IQueryHandler<GetHolidaysQuery, IReadOnlyList<PublicHolidayDto>>
{
    public async Task<IReadOnlyList<PublicHolidayDto>> HandleAsync(GetHolidaysQuery query, CancellationToken cancellationToken = default)
    {
        var holidays = await dbContext.PublicHolidays.AsNoTracking()
            .OrderBy(holiday => holiday.Date)
            .ThenBy(holiday => holiday.Location)
            .ToListAsync(cancellationToken);

        return [.. holidays.Select(holiday => holiday.ToDto())];
    }
}

public record AddHolidaysCommand(AddHolidaysRequest Request) : ICommand<Result<IReadOnlyList<PublicHolidayDto>>>;

/// <summary>A day that is there already gets the new name, so the same list can be added again after a correction.</summary>
public class AddHolidaysCommandHandler(IAppDbContext dbContext) : ICommandHandler<AddHolidaysCommand, Result<IReadOnlyList<PublicHolidayDto>>>
{
    private const int FirstYear = 2000;
    private const int LastYear = 2100;

    public async Task<Result<IReadOnlyList<PublicHolidayDto>>> HandleAsync(AddHolidaysCommand command, CancellationToken cancellationToken = default)
    {
        var location = command.Request.Location?.Trim() ?? string.Empty;
        var days = command.Request.Days.DistinctBy(day => day.Date).ToList();

        if (days.Find(day => day.Date.Year is < FirstYear or > LastYear) is { } wrong)
        {
            return new Invalid($"{wrong.Date:yyyy-MM-dd} is not a year we can plan with.");
        }

        DateOnly[] dates = [.. days.Select(day => day.Date)];
        var existing = await dbContext.PublicHolidays
            .Where(holiday => dates.Contains(holiday.Date))
            .ToListAsync(cancellationToken);

        List<PublicHoliday> saved = [with(capacity: days.Count)];
        foreach (var day in days)
        {
            var holiday = existing.Find(candidate =>
                candidate.Date == day.Date && candidate.Location.Equals(location, StringComparison.OrdinalIgnoreCase));

            if (holiday is null)
            {
                holiday = new PublicHoliday { Date = day.Date, Location = location };
                dbContext.PublicHolidays.Add(holiday);
            }

            holiday.Name = day.Name.Trim();
            saved.Add(holiday);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return saved.ConvertAll(holiday => holiday.ToDto());
    }
}

public record DeleteHolidayCommand(Guid Id) : ICommand<bool>;

public class DeleteHolidayCommandHandler(IAppDbContext dbContext) : ICommandHandler<DeleteHolidayCommand, bool>
{
    public async Task<bool> HandleAsync(DeleteHolidayCommand command, CancellationToken cancellationToken = default)
    {
        var holiday = await dbContext.PublicHolidays.FirstOrDefaultAsync(candidate => candidate.Id == command.Id, cancellationToken);
        if (holiday is null) return false;

        dbContext.PublicHolidays.Remove(holiday);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
