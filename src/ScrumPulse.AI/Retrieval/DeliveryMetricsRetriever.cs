namespace ScrumPulse.AI.Retrieval;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.AI.Strategies;
using ScrumPulse.Application.CQRS.Holidays;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;

public sealed class DeliveryMetricsRetriever(IAppDbContext dbContext) : IDeliveryMetricsRetriever
{
    /// <inheritdoc />
    public async Task<InsightContext> BuildMemberContextAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        var person = await dbContext.TeamMembers
            .AsNoTracking()
            .Where(member => member.Id == memberId)
            .Select(member => new { member.Name, member.Location })
            .FirstOrDefaultAsync(cancellationToken);
        var holidays = await dbContext.LoadHolidayCalendarAsync(cancellationToken);
        var daysOff = holidays.DaysOffAt(person?.Location ?? string.Empty);

        var memberWorkItems = await dbContext.WorkItems
            .AsNoTracking()
            .Include(workItem => workItem.Sprint)
            .Where(workItem => workItem.AssigneeId == memberId)
            .ToListAsync(cancellationToken);

        var totalAssigned = memberWorkItems.Count;
        var completed = memberWorkItems.Count(workItem => workItem.Status == WorkItemStatus.Done);
        var storyPoints = memberWorkItems
            .Where(workItem => workItem.Status == WorkItemStatus.Done)
            .Sum(workItem => workItem.StoryPoints);
        var devCycleItems = memberWorkItems
            .Where(workItem => workItem.DevCycleTimeHours != null)
            .ToList();
        var avgDevCycleHours = devCycleItems.Count > 0
            ? devCycleItems.Average(workItem => workItem.DevCycleTimeHours!.Value)
            : 0;
        var reviewLatencyItems = memberWorkItems
            .Where(workItem => workItem.PrReviewLatencyHours != null)
            .ToList();
        var avgReviewLatencyHours = reviewLatencyItems.Count > 0
            ? reviewLatencyItems.Average(workItem => workItem.PrReviewLatencyHours!.Value)
            : 0;

        var approvedLeaves = await dbContext.TeamLeaves
            .AsNoTracking()
            .Where(leave => leave.TeamMemberId == memberId && leave.IsApproved)
            .ToListAsync(cancellationToken);
        var approvedLeaveDays = approvedLeaves.Sum(leave => leave.CountDays(daysOff));

        var standupCount = await dbContext.DailyStandups
            .AsNoTracking()
            .CountAsync(standup => standup.TeamMemberId == memberId, cancellationToken);

        var techTalksGiven = await dbContext.TechTalkLogs
            .AsNoTracking()
            .CountAsync(talk => talk.PresenterId == memberId, cancellationToken);

        var kudosReceived = await dbContext.KudosCards
            .AsNoTracking()
            .CountAsync(kudos => kudos.ReceiverId == memberId, cancellationToken);

        var latestFeedback = await dbContext.Monthly1on1Feedbacks
            .AsNoTracking()
            .Where(feedback => feedback.TeamMemberId == memberId)
            .OrderByDescending(feedback => feedback.CreatedAtUtc)
            .Select(feedback => new
            {
                feedback.HappinessIndex,
                feedback.SmRating,
                feedback.ActionItems
            })
            .FirstOrDefaultAsync(cancellationToken);

        return new InsightContext
        {
            MemberId = memberId,
            MemberName = string.IsNullOrWhiteSpace(person?.Name) ? "this engineer" : person.Name,
            TotalAssigned = totalAssigned,
            CompletedItems = completed,
            TotalStoryPoints = storyPoints,
            AvgDevCycleHours = avgDevCycleHours,
            AvgReviewLatencyHours = avgReviewLatencyHours,
            TotalLeaveDays = approvedLeaveDays,
            NetCapacityHours = await CalculateNetCapacityHoursAsync(approvedLeaves, daysOff, cancellationToken),
            StandupCount = standupCount,
            TechTalksGiven = techTalksGiven,
            KudosReceived = kudosReceived,
            HappinessIndex = latestFeedback?.HappinessIndex ?? 0,
            SmRating = latestFeedback?.SmRating ?? 0,
            LastActionItems = latestFeedback?.ActionItems
        };
    }

    /// <inheritdoc />
    public async Task<InsightContext> BuildSprintContextAsync(Guid sprintId, CancellationToken cancellationToken = default)
    {
        var sprint = await dbContext.Sprints
            .AsNoTracking()
            .Where(candidate => candidate.Id == sprintId)
            .Select(candidate => new
            {
                candidate.Name,
                candidate.CommittedStoryPoints,
                candidate.ConfidenceScore,
                candidate.StartDate,
                candidate.EndDate
            })
            .FirstOrDefaultAsync(cancellationToken);

        var deliveredPoints = await dbContext.WorkItems
            .AsNoTracking()
            .Where(workItem => workItem.SprintId == sprintId && workItem.Status == WorkItemStatus.Done)
            .SumAsync(workItem => (int?)workItem.StoryPoints, cancellationToken) ?? 0;

        var activeBlockers = await dbContext.Blockers
            .AsNoTracking()
            // IsResolved is computed and cannot be used in a query.
            .CountAsync(blocker => blocker.SprintId == sprintId && blocker.ResolvedAtUtc == null, cancellationToken);

        var leaveDays = 0.0;
        if (sprint is not null)
        {
            var sprintStart = sprint.StartDate.Date;
            var dayAfterSprint = sprint.EndDate.Date.AddDays(1);

            var holidays = await dbContext.LoadHolidayCalendarAsync(cancellationToken);
            var sprintLeaves = await dbContext.TeamLeaves
                .AsNoTracking()
                .Include(leave => leave.TeamMember)
                .Where(leave => leave.IsApproved
                    && leave.StartDate < dayAfterSprint
                    && leave.EndDate >= sprintStart)
                .ToListAsync(cancellationToken);

            leaveDays = sprintLeaves.Sum(leave => leave.WorkingDaysWithin(
                sprint.StartDate,
                sprint.EndDate,
                holidays.DaysOffAt(leave.TeamMember?.Location ?? leave.Location)));
        }

        var techTalks = await dbContext.TechTalkLogs.AsNoTracking().CountAsync(cancellationToken);

        return new InsightContext
        {
            SprintId = sprintId,
            SprintName = string.IsNullOrWhiteSpace(sprint?.Name) ? "the current sprint" : sprint.Name,
            CommittedPoints = sprint?.CommittedStoryPoints ?? 0,
            DeliveredPoints = deliveredPoints,
            ConfidenceScore = sprint?.ConfidenceScore ?? 0,
            ActiveBlockers = activeBlockers,
            TotalLeaveDays = leaveDays,
            TotalTechTalks = techTalks
        };
    }

    /// <inheritdoc />
    public async Task<InsightContext> BuildPortfolioContextAsync(CancellationToken cancellationToken = default)
    {
        var workItems = await dbContext.WorkItems
            .AsNoTracking()
            .GroupBy(_ => 1)
            .Select(group => new
            {
                Total = group.Count(),
                Completed = group.Count(workItem => workItem.Status == WorkItemStatus.Done),
                StoryPoints = group
                    .Where(workItem => workItem.Status == WorkItemStatus.Done)
                    .Sum(workItem => (int?)workItem.StoryPoints) ?? 0,
                EscapedDefects = group.Count(workItem =>
                    workItem.Type == WorkItemType.Bug && workItem.IsEscapedDefect)
            })
            .FirstOrDefaultAsync(cancellationToken);

        var blockers = await dbContext.Blockers
            .AsNoTracking()
            .GroupBy(_ => 1)
            .Select(group => new
            {
                Total = group.Count(),
                Resolved = group.Count(blocker => blocker.ResolvedAtUtc != null)
            })
            .FirstOrDefaultAsync(cancellationToken);

        return new InsightContext
        {
            SprintsCount = await dbContext.Sprints.AsNoTracking().CountAsync(cancellationToken),
            TotalWorkItems = workItems?.Total ?? 0,
            CompletedItems = workItems?.Completed ?? 0,
            TotalStoryPoints = workItems?.StoryPoints ?? 0,
            EscapedDefects = workItems?.EscapedDefects ?? 0,
            TotalBlockers = blockers?.Total ?? 0,
            ResolvedBlockers = blockers?.Resolved ?? 0,
            ActiveBlockers = (blockers?.Total ?? 0) - (blockers?.Resolved ?? 0),
            TotalKudos = await dbContext.KudosCards.AsNoTracking().CountAsync(cancellationToken),
            TotalTechTalks = await dbContext.TechTalkLogs.AsNoTracking().CountAsync(cancellationToken)
        };
    }

    /// <inheritdoc />
    public async Task<InsightContext?> BuildActiveSprintContextAsync(CancellationToken cancellationToken = default)
    {
        var activeSprintId = await dbContext.Sprints
            .AsNoTracking()
            .Where(sprint => sprint.IsActive)
            .Select(sprint => (Guid?)sprint.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return activeSprintId is null
            ? null
            : await BuildSprintContextAsync(activeSprintId.Value, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BlockerSummary>> GetOpenBlockersAsync(
        int maximumResults,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        var openBlockers = await dbContext.Blockers
            .AsNoTracking()
            // IsResolved is computed and cannot be used in a query.
            .Where(blocker => blocker.ResolvedAtUtc == null)
            .OrderBy(blocker => blocker.RaisedAtUtc)
            .Take(maximumResults)
            .Select(blocker => new
            {
                blocker.Category,
                blocker.RaisedAtUtc,
                blocker.SlaHoursLimit
            })
            .ToListAsync(cancellationToken);

        return
        [
            .. openBlockers.Select(blocker =>
            {
                var hoursWaiting = (now - blocker.RaisedAtUtc).TotalHours;

                return new BlockerSummary(
                    blocker.Category.ToString(),
                    Math.Round(hoursWaiting, 1),
                    hoursWaiting > blocker.SlaHoursLimit);
            })
        ];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetMemberNamesAsync(CancellationToken cancellationToken = default) =>
        await dbContext.TeamMembers
            .AsNoTracking()
            .Select(member => member.Name)
            .ToListAsync(cancellationToken);

    /// <summary>
    /// Hours a member has left in the active sprint after leave. Zero without a sprint, shown as "not measurable".
    /// </summary>
    private async Task<double> CalculateNetCapacityHoursAsync(
        IReadOnlyList<TeamLeave> approvedLeaves,
        IReadOnlySet<DateOnly> daysOff,
        CancellationToken cancellationToken)
    {
        var activeSprint = await dbContext.Sprints
            .AsNoTracking()
            .Where(sprint => sprint.IsActive)
            .Select(sprint => new { sprint.StartDate, sprint.EndDate, sprint.DailyWorkingHours })
            .FirstOrDefaultAsync(cancellationToken);

        if (activeSprint is null || activeSprint.DailyWorkingHours <= 0)
        {
            return 0;
        }

        var workingDays = WorkingHoursCalculator.CountWorkingDays(
            activeSprint.StartDate,
            activeSprint.EndDate,
            daysOff);

        var leaveDays = approvedLeaves.Sum(leave =>
            leave.WorkingDaysWithin(activeSprint.StartDate, activeSprint.EndDate, daysOff));

        return Math.Max(0, (workingDays - leaveDays) * activeSprint.DailyWorkingHours);
    }
}
