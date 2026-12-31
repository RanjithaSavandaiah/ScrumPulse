namespace ScrumPulse.Infrastructure.Services;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.CQRS.Holidays;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Reports;
using ScrumPulse.Application.Services;
using ScrumPulse.Domain.Entities;

public class DeveloperReportService(IAppDbContext dbContext, ITenantContext tenantContext, TimeProvider timeProvider) : IDeveloperReportService
{
    private const int DefaultSprintCount = 6;

    public async Task<DeveloperReportDto?> CreateAsync(Guid? fromSprintId, Guid? toSprintId, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var sprints = await ChooseSprintsAsync(fromSprintId, toSprintId, now, cancellationToken);
        if (sprints.Count == 0) return null;

        Guid[] sprintIds = [.. sprints.Select(sprint => sprint.Id)];
        var firstDay = sprints[0].StartDate.Date;
        var dayAfter = sprints[^1].EndDate.Date.AddDays(1);

        var items = await dbContext.WorkItems.AsNoTracking()
            .Include(item => item.Sprint)
            .Where(item => item.SprintId != null && sprintIds.Contains(item.SprintId.Value))
            .ToListAsync(cancellationToken);

        string[] keys = [.. items.Select(item => item.Key).Concat(items.Select(item => item.ParentKey).OfType<string>()).Distinct()];
        var related = await dbContext.WorkItems.AsNoTracking()
            .Where(item => keys.Contains(item.Key) || (item.ParentKey != null && keys.Contains(item.ParentKey)))
            .ToListAsync(cancellationToken);

        var squadName = await dbContext.Teams
            .Where(team => team.Id == tenantContext.CurrentTeamId)
            .Select(team => team.Name)
            .FirstOrDefaultAsync(cancellationToken);

        return DeveloperReportBuilder.Build(new DeveloperReportData(
            squadName ?? "Squad",
            sprints,
            await dbContext.TeamMembers.AsNoTracking().ToListAsync(cancellationToken),
            items,
            related,
            await dbContext.PullRequestReviewLogs.AsNoTracking()
                .Where(log => log.SprintId != null && sprintIds.Contains(log.SprintId.Value))
                .ToListAsync(cancellationToken),
            await dbContext.TeamLeaves.AsNoTracking()
                .Where(leave => leave.IsApproved && leave.StartDate < dayAfter && leave.EndDate >= firstDay)
                .ToListAsync(cancellationToken),
            await dbContext.LoadHolidayCalendarAsync(cancellationToken),
            await dbContext.DailyStandups.AsNoTracking()
                .Where(standup => standup.SprintId != null && sprintIds.Contains(standup.SprintId.Value))
                .ToListAsync(cancellationToken),
            await dbContext.KudosCards.AsNoTracking()
                .Where(kudos => kudos.CreatedAtUtc >= firstDay && kudos.CreatedAtUtc < dayAfter)
                .ToListAsync(cancellationToken),
            await dbContext.Blockers.AsNoTracking()
                .Where(blocker => blocker.SprintId != null && sprintIds.Contains(blocker.SprintId.Value))
                .ToListAsync(cancellationToken),
            now));
    }

    private async Task<List<Sprint>> ChooseSprintsAsync(Guid? fromSprintId, Guid? toSprintId, DateTime now, CancellationToken cancellationToken)
    {
        var started = await dbContext.Sprints.AsNoTracking()
            .Where(sprint => sprint.StartDate <= now)
            .OrderBy(sprint => sprint.StartDate)
            .ToListAsync(cancellationToken);

        var from = fromSprintId is null
            ? Math.Max(0, started.Count - DefaultSprintCount)
            : started.FindIndex(sprint => sprint.Id == fromSprintId);
        var to = toSprintId is null ? started.Count - 1 : started.FindIndex(sprint => sprint.Id == toSprintId);

        return from < 0 || to < 0 ? [] : started[Math.Min(from, to)..(Math.Max(from, to) + 1)];
    }
}
