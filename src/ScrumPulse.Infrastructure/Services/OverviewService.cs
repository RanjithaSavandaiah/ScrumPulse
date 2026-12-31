namespace ScrumPulse.Infrastructure.Services;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Reports;
using ScrumPulse.Application.Services;

public class OverviewService(IAppDbContext dbContext, TimeProvider timeProvider) : IOverviewService
{
    private const int SprintCount = 6;

    public async Task<OverviewDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var sprints = await dbContext.Sprints.AsNoTracking()
            .Where(sprint => sprint.StartDate <= now)
            .OrderByDescending(sprint => sprint.StartDate)
            .Take(SprintCount)
            .ToListAsync(cancellationToken);
        sprints.Reverse();

        Guid[] sprintIds = [.. sprints.Select(sprint => sprint.Id)];
        var items = await dbContext.WorkItems.AsNoTracking()
            .Include(item => item.Sprint)
            .Where(item => item.SprintId != null && sprintIds.Contains(item.SprintId.Value))
            .ToListAsync(cancellationToken);
        var blockers = await dbContext.Blockers.AsNoTracking()
            .Where(blocker => blocker.SprintId != null && sprintIds.Contains(blocker.SprintId.Value))
            .ToListAsync(cancellationToken);

        var itemsBySprint = items.ToLookup(item => item.SprintId);
        var blockersBySprint = blockers.ToLookup(blocker => blocker.SprintId);

        var (patternsChecked, found) = SprintPatternFinder.Find([.. sprints.Select(sprint => new SprintRecord(
            sprint,
            [.. itemsBySprint[sprint.Id]],
            [.. blockersBySprint[sprint.Id]],
            HasEnded: sprint.EndDate.Date < now.Date))]);

        var lastSync = await dbContext.WorkItems.MaxAsync(item => item.LastSyncedAtUtc, cancellationToken);

        return new OverviewDto(lastSync, sprints.Count, patternsChecked, found);
    }
}
