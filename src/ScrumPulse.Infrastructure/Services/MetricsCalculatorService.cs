namespace ScrumPulse.Infrastructure.Services;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.CQRS.Holidays;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Services;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Enums;

public class MetricsCalculatorService(IAppDbContext dbContext) : IMetricsCalculatorService
{
    private const double ScrumMasterCapacityFactor = 0.75;
    private const double CdlCapacityFactor = 0.5;
    private const double HoursPerStoryPoint = 6.5;

    private const int VelocityCommitmentWeight = 25;
    private const int BlockerSlaResolutionWeight = 20;
    private const int PrCodeReviewLatencyWeight = 15;
    private const int TeamMoraleFlowWeight = 15;
    private const int QualityGateContainmentWeight = 15;
    private const int CapacityCalibrationWeight = 10;
    private const double PercentageDivisor = 100.0;
    private const double PercentageMultiplier = 100.0;

    public async Task<SprintCapacityDto> CalculateSprintCapacityAsync(Guid sprintId, CancellationToken cancellationToken = default)
    {
        var sprint = await dbContext.Sprints.FirstOrDefaultAsync(sprintEntity => sprintEntity.Id == sprintId, cancellationToken);
        var membersQuery = dbContext.TeamMembers.Where(teamMember => teamMember.IsActive && 
            teamMember.Role != RoleType.ProductOwner && 
            teamMember.Role != RoleType.ClientStakeholder && 
            teamMember.Role != RoleType.AgileCoach);
        List<Domain.Entities.TeamMember> members;
        if (sprint?.TeamId.HasValue == true)
        {
            var squadMembers = await membersQuery.Where(teamMember => teamMember.TeamId == sprint.TeamId.Value).ToListAsync(cancellationToken);
            members = squadMembers.Count > 0 ? squadMembers : await membersQuery.ToListAsync(cancellationToken);
        }
        else
        {
            members = await membersQuery.ToListAsync(cancellationToken);
        }

        var holidays = await dbContext.LoadHolidayCalendarAsync(cancellationToken);
        int WorkingDaysWithout(IReadOnlySet<DateOnly> daysOff) => sprint is null ? 0 : CalculateWorkingDays(sprint.StartDate, sprint.EndDate, daysOff);
        int weekdays = WorkingDaysWithout(new HashSet<DateOnly>());
        double baseDailyHours = sprint?.DailyWorkingHours ?? 0;

        var leavesQuery = dbContext.TeamLeaves.Where(leave => leave.IsApproved);
        if (sprint != null)
        {
            var sprintStart = sprint.StartDate.Date;
            var dayAfterSprint = sprint.EndDate.Date.AddDays(1);
            leavesQuery = leavesQuery.Where(leave => leave.StartDate < dayAfterSprint && leave.EndDate >= sprintStart);
        }
        var leaves = await leavesQuery.ToListAsync(cancellationToken);

        var blockers = await dbContext.Blockers
            .Where(blocker => blocker.SprintId == sprintId)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        double totalBlockerHoursAll = Math.Round(blockers.Sum(blocker => blocker.BlockedHours), 1);

        List<MemberCapacityDto> memberBreakdown = [];
        double totalLeaveDaysAll = 0;
        double totalAvailableHoursAll = 0;
        int totalSuggestedPointsAll = 0;

        foreach (var member in members)
        {
            var memberLeaves = leaves.Where(leave => leave.TeamMemberId == member.Id).ToList();
            var daysOff = holidays.DaysOffAt(member.Location);
            int workingDays = WorkingDaysWithout(daysOff);
            double memberLeaveDays = memberLeaves.Sum(leave => sprint is null ? leave.TotalDays : leave.WorkingDaysWithin(sprint.StartDate, sprint.EndDate, daysOff));
            totalLeaveDaysAll += memberLeaveDays;

            double netDays = Math.Max(0.0, workingDays - memberLeaveDays);
            double dailyProductiveHours = member.Role switch
            {
                RoleType.ScrumMaster => Math.Round(baseDailyHours * ScrumMasterCapacityFactor, 1),
                RoleType.Cdl => Math.Round(baseDailyHours * CdlCapacityFactor, 1),
                _ => baseDailyHours
            };

            double availableHours = Math.Round(netDays * dailyProductiveHours, 1);
            totalAvailableHoursAll += availableHours;

            int suggestedPoints = (int)Math.Round(availableHours / HoursPerStoryPoint);
            totalSuggestedPointsAll += suggestedPoints;

            double memberBlockerHours = Math.Round(blockers.Where(raisedBlocker => raisedBlocker.RaisedById == member.Id).Sum(raisedBlocker => raisedBlocker.BlockedHours), 1);
            double memberNetAvailableHours = Math.Max(0.0, Math.Round(availableHours - memberBlockerHours, 1));

            memberBreakdown.Add(new MemberCapacityDto(
                member.Id,
                member.Name,
                workingDays,
                memberLeaveDays,
                availableHours,
                suggestedPoints,
                memberBlockerHours,
                memberNetAvailableHours,
                weekdays - workingDays
            ));
        }

        double finalNetHours = Math.Max(0.0, Math.Round(totalAvailableHoursAll - totalBlockerHoursAll, 1));
        int finalCalibratedPoints = (int)Math.Round(finalNetHours / HoursPerStoryPoint);

        return new SprintCapacityDto(
            sprintId,
            sprint?.Name ?? "Sprint",
            WorkingDaysWithout(holidays.DaysOffAtAll(members.Select(member => member.Location))),
            members.Count,
            totalLeaveDaysAll,
            Math.Round(totalAvailableHoursAll, 1),
            finalCalibratedPoints,
            sprint?.CommittedStoryPoints ?? finalCalibratedPoints,
            memberBreakdown,
            totalBlockerHoursAll,
            finalNetHours
        );
    }

    public async Task<ExecutiveReportDto> GenerateExecutiveReportAsync(Guid sprintId, CancellationToken cancellationToken = default)
    {
        var sprint = await dbContext.Sprints.FirstOrDefaultAsync(sprintEntity => sprintEntity.Id == sprintId, cancellationToken);
        var workItems = await dbContext.WorkItems.Where(workItem => workItem.SprintId == sprintId).ToListAsync(cancellationToken);
        var blockers = await dbContext.Blockers.Where(blocker => blocker.SprintId == sprintId).ToListAsync(cancellationToken);

        int committedPoints = sprint?.CommittedStoryPoints ?? workItems.Sum(workItem => workItem.StoryPoints);
        int deliveredPoints = workItems.Where(workItem => workItem.Status == WorkItemStatus.Done).Sum(workItem => workItem.StoryPoints);
        int inFlightPoints = workItems.Where(workItem => workItem.Status != WorkItemStatus.Done && workItem.Status != WorkItemStatus.Backlog).Sum(workItem => workItem.StoryPoints);

        int sayDoRatio = committedPoints > 0 ? (int)Math.Round((deliveredPoints / (double)committedPoints) * PercentageMultiplier) : 0;
        int activeBlockers = blockers.Count(blocker => !blocker.IsResolved);
        int escapedDefects = workItems.Count(workItem => workItem.IsEscapedDefect);
        int inSprintBugs = workItems.Count(workItem => workItem.Type == WorkItemType.Bug);

        var completedItems = workItems.Where(workItem => workItem.Status == WorkItemStatus.Done).ToList();

        double avgPickup = completedItems.Where(item => item.PickupLatencyHours.HasValue).Select(item => item.PickupLatencyHours!.Value).DefaultIfEmpty(0).Average();
        double avgDev = completedItems.Where(item => item.DevCycleTimeHours.HasValue).Select(item => item.DevCycleTimeHours!.Value).DefaultIfEmpty(0).Average();
        double avgReview = completedItems.Where(item => item.PrReviewLatencyHours.HasValue).Select(item => item.PrReviewLatencyHours!.Value).DefaultIfEmpty(0).Average();
        double avgMerge = completedItems.Where(item => item.PrMergeLatencyHours.HasValue).Select(item => item.PrMergeLatencyHours!.Value).DefaultIfEmpty(0).Average();
        double avgQa = completedItems.Where(item => item.QaTestingLatencyHours.HasValue).Select(item => item.QaTestingLatencyHours!.Value).DefaultIfEmpty(0).Average();
        double avgTotal = avgPickup + avgDev + avgReview + avgMerge + avgQa;
        double avgBlockerRes = blockers.Where(blocker => blocker.IsResolved).Select(blocker => blocker.HoursWaiting).DefaultIfEmpty(0).Average();

        double totalBlockedHours = Math.Round(blockers.Sum(blocker => blocker.BlockedHours), 1);
        int lostStoryPoints = (int)Math.Round(totalBlockedHours / HoursPerStoryPoint);
        string blockerCapacityImpactSummary = totalBlockedHours > 0
            ? $"Blockers cost {totalBlockedHours} hours, about {lostStoryPoints} story points."
            : "No hours were lost to blockers.";

        string markdownSummary = $"""
        # {sprint?.Name ?? "All sprints"}

        - Delivered: {deliveredPoints} of {committedPoints} story points ({sayDoRatio}%)
        - Bugs found in production: {escapedDefects}
        - Open blockers: {activeBlockers}. {blockerCapacityImpactSummary}

        ## Average time per work item

        - Until pick-up: {avgPickup:0.#}h
        - Development: {avgDev:0.#}h
        - Review: {avgReview:0.#}h
        - Merge: {avgMerge:0.#}h
        - QA: {avgQa:0.#}h
        - Total: {avgTotal:0.#}h
        """;

        return new ExecutiveReportDto(
            sprintId,
            sprint?.Name ?? "Sprint",
            sprint?.Goal ?? string.Empty,
            sayDoRatio,
            committedPoints,
            deliveredPoints,
            inFlightPoints,
            Math.Round(avgPickup, 1),
            Math.Round(avgDev, 1),
            Math.Round(avgReview, 1),
            Math.Round(avgMerge, 1),
            Math.Round(avgQa, 1),
            Math.Round(avgTotal, 1),
            activeBlockers,
            Math.Round(avgBlockerRes, 1),
            escapedDefects,
            inSprintBugs,
            markdownSummary,
            totalBlockedHours,
            lostStoryPoints,
            blockerCapacityImpactSummary
        );
    }

    public async Task<SprintVelocityTrendDto> GetVelocityTrendAsync(int count = 6, CancellationToken cancellationToken = default)
    {
        var sprints = await dbContext.Sprints
            .OrderByDescending(sprint => sprint.StartDate)
            .Take(Math.Clamp(count, 1, 24))
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        sprints.Reverse();

        var sprintIds = sprints.Select(sprint => sprint.Id).ToList();
        var doneItems = await dbContext.WorkItems
            .Where(workItem => workItem.SprintId.HasValue && sprintIds.Contains(workItem.SprintId.Value) && workItem.Status == WorkItemStatus.Done)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        List<SprintVelocityDataPointDto> dataPoints = [];
        double runningDeliveredSum = 0;
        int index = 0;

        foreach (var sprint in sprints)
        {
            index++;
            int delivered = doneItems.Where(workItem => workItem.SprintId == sprint.Id).Sum(workItem => workItem.StoryPoints);
            int committed = sprint.CommittedStoryPoints > 0 ? sprint.CommittedStoryPoints : delivered;
            int sayDo = committed > 0 ? (int)Math.Min(100, Math.Round((delivered / (double)committed) * PercentageMultiplier)) : 0;
            
            runningDeliveredSum += delivered;
            double rollingAvg = Math.Round(runningDeliveredSum / index, 1);

            dataPoints.Add(new SprintVelocityDataPointDto(
                sprint.Id,
                sprint.Name,
                sprint.StartDate,
                sprint.EndDate,
                committed,
                delivered,
                sayDo,
                rollingAvg
            ));
        }

        double overallAvg = dataPoints.Count > 0 ? Math.Round(dataPoints.Average(point => point.DeliveredPoints), 1) : 0;
        double predictability = dataPoints.Count > 0 ? Math.Round(dataPoints.Average(point => point.SayDoPercentage), 1) : 0;

        return new SprintVelocityTrendDto(dataPoints, overallAvg, predictability);
    }

    private const string CapacityNotMeasured = "Not Measured";

    /// <summary>How far the commitment exceeds the capacity.</summary>
    private static (int Score, string Status) ScoreCommitment(int committed, int recommended)
    {
        if (committed <= 0 || recommended <= 0)
        {
            return (100, CapacityNotMeasured);
        }

        return (committed / (double)recommended) switch
        {
            <= 1.0 => (100, "Balanced"),
            <= 1.15 => (75, "Tight"),
            <= 1.3 => (50, "Stretched"),
            _ => (25, "Overcommitted")
        };
    }

    public async Task<SprintHealthDto> CalculateSprintHealthAsync(Guid sprintId, CancellationToken cancellationToken = default)
    {
        var sprint = await dbContext.Sprints.FirstOrDefaultAsync(sprintEntity => sprintEntity.Id == sprintId, cancellationToken);
        var sprintName = sprint?.Name ?? "Active Sprint";

        var workItems = await dbContext.WorkItems.Where(workItem => workItem.SprintId == sprintId).AsNoTracking().ToListAsync(cancellationToken);
        var blockers = await dbContext.Blockers.Where(blocker => blocker.SprintId == sprintId).AsNoTracking().ToListAsync(cancellationToken);
        var standups = await dbContext.DailyStandups.Where(standup => standup.SprintId == sprintId).AsNoTracking().ToListAsync(cancellationToken);

        int committed = sprint?.CommittedStoryPoints ?? 0;
        int delivered = workItems.Where(workItem => workItem.Status == WorkItemStatus.Done).Sum(workItem => workItem.StoryPoints);
        int sayDoPercent = committed > 0 ? (int)Math.Min(100, Math.Round((delivered / (double)committed) * PercentageMultiplier)) : (workItems.Count > 0 ? 50 : 100);

        // Say-Do, 25%
        int sayDoScore = Math.Min(100, (int)(sayDoPercent * 1.0));
        var commitmentFactor = new SprintHealthFactorDto(
            "Velocity & Commitment",
            sayDoScore,
            VelocityCommitmentWeight,
            sayDoScore >= 80 ? "Optimal" : (sayDoScore >= 60 ? "Moderate" : "At Risk"),
            $"{delivered}/{committed} Story Points delivered ({sayDoPercent}% Say-Do)"
        );

        // Blockers, 20%
        int activeBlockers = blockers.Count(blocker => !blocker.IsResolved);
        int breachedBlockers = blockers.Count(blocker => blocker.IsSlaBreached);
        int blockerScore = Math.Max(0, 100 - (activeBlockers * 20) - (breachedBlockers * 30));
        var blockerFactor = new SprintHealthFactorDto(
            "Blocker Management & SLAs",
            blockerScore,
            BlockerSlaResolutionWeight,
            blockerScore >= 80 ? "Optimal" : (blockerScore >= 50 ? "Moderate" : "Critical"),
            $"{activeBlockers} active blockers ({breachedBlockers} breached SLA)"
        );

        // Review time, 15%
        var prLatencies = workItems.Where(workItem => workItem.PrReviewLatencyHours.HasValue).Select(workItem => workItem.PrReviewLatencyHours!.Value).ToList();
        double avgPrLatency = prLatencies.Count > 0 ? prLatencies.Average() : 0;
        int prScore = avgPrLatency <= 4.0 ? 100 : (avgPrLatency <= 8.0 ? 80 : (avgPrLatency <= 16.0 ? 50 : 25));
        var reviewFactor = new SprintHealthFactorDto(
            "PR Code Review Latency",
            prScore,
            PrCodeReviewLatencyWeight,
            prScore >= 80 ? "Optimal" : (prScore >= 50 ? "Needs Improvement" : "Bottleneck"),
            $"Avg PR turnaround {Math.Round(avgPrLatency, 1)}h (Target < 6h)"
        );

        // Mood, 15%
        var moodScores = standups.Where(standup => standup.MoodScore > 0).Select(standup => standup.MoodScore).ToList();
        double avgMood = moodScores.Count > 0 ? moodScores.Average() : 4.0;
        int moodScore = (int)Math.Clamp(Math.Round(avgMood * 20), 0, 100);
        var moodFactor = new SprintHealthFactorDto(
            "Team Morale & Flow",
            moodScore,
            TeamMoraleFlowWeight,
            moodScore >= 80 ? "High Morale" : (moodScore >= 60 ? "Steady" : "Burnout Risk"),
            $"Avg standup sentiment: {Math.Round(avgMood, 1)}/5"
        );

        // Escaped defects, 15%
        int escapedDefects = workItems.Count(workItem => workItem.IsEscapedDefect);
        int bugs = workItems.Count(workItem => workItem.Type == WorkItemType.Bug);
        int qualityScore = Math.Max(0, 100 - (escapedDefects * 40) - (bugs * 10));
        var qualityFactor = new SprintHealthFactorDto(
            "Quality Gates & Defect Containment",
            qualityScore,
            QualityGateContainmentWeight,
            qualityScore >= 80 ? "Good" : (qualityScore >= 50 ? "Warning" : "High Risk"),
            $"{escapedDefects} escaped defects, {bugs} in-sprint bugs"
        );

        // Commitment, 10%
        var capacity = await CalculateSprintCapacityAsync(sprintId, cancellationToken);
        var (capacityScore, capacityStatus) = ScoreCommitment(committed, capacity.RecommendedStoryPoints);
        var capacityFactor = new SprintHealthFactorDto(
            "Capacity Calibration",
            capacityScore,
            CapacityCalibrationWeight,
            capacityStatus,
            capacityStatus == CapacityNotMeasured
                ? "Needs a commitment and an available roster to compare"
                : $"{committed} points committed against a recommended {capacity.RecommendedStoryPoints}"
        );

        var factors = new List<SprintHealthFactorDto> { commitmentFactor, blockerFactor, reviewFactor, moodFactor, qualityFactor, capacityFactor };
        double weightedSum = factors.Sum(factor => factor.Score * (factor.Weight / PercentageDivisor));
        int overallScore = (int)Math.Clamp(Math.Round(weightedSum), 0, 100);

        string grade = overallScore >= 85 ? "Optimal" : (overallScore >= 70 ? "Good" : (overallScore >= 55 ? "Needs Attention" : "At Risk"));
        string summary = overallScore >= 85
            ? "Sprint is on track, with no significant delivery, quality or morale concerns."
            : (overallScore >= 70
                ? "Sprint is on track with minor risk items. Focus on unblocking pending PRs and closing active blockers."
                : "Sprint requires Scrum Master intervention to address blockers or scope misalignment.");

        return new SprintHealthDto(
            sprintId,
            sprintName,
            overallScore,
            grade,
            summary,
            factors,
            DateTime.UtcNow
        );
    }

    public static int CalculateWorkingDays(DateTime startDate, DateTime endDate, IReadOnlySet<DateOnly>? daysOff = null) =>
        endDate.Date < startDate.Date ? 0 : Math.Max(1, WorkingHoursCalculator.CountWorkingDays(startDate, endDate, daysOff));

    public async Task<SprintComparisonDto> CompareSprintsAsync(Guid sprintAId, Guid sprintBId, CancellationToken cancellationToken = default)
    {
        var sprintA = await dbContext.Sprints
            .Include(sprint => sprint.WorkItems)
            .Include(sprint => sprint.Blockers)
            .FirstOrDefaultAsync(sprint => sprint.Id == sprintAId, cancellationToken)
            ?? throw new KeyNotFoundException($"Sprint {sprintAId} not found");
        var sprintB = await dbContext.Sprints
            .Include(sprint => sprint.WorkItems)
            .Include(sprint => sprint.Blockers)
            .FirstOrDefaultAsync(sprint => sprint.Id == sprintBId, cancellationToken)
            ?? throw new KeyNotFoundException($"Sprint {sprintBId} not found");

        var deliveredA = sprintA.WorkItems.Where(workItem => workItem.Status == WorkItemStatus.Done).Sum(workItem => workItem.StoryPoints);
        var deliveredB = sprintB.WorkItems.Where(workItem => workItem.Status == WorkItemStatus.Done).Sum(workItem => workItem.StoryPoints);

        var sayDoA = sprintA.CommittedStoryPoints > 0 ? Math.Round((double)deliveredA / sprintA.CommittedStoryPoints * PercentageMultiplier, 1) : 0;
        var sayDoB = sprintB.CommittedStoryPoints > 0 ? Math.Round((double)deliveredB / sprintB.CommittedStoryPoints * PercentageMultiplier, 1) : 0;

        var blockersA = sprintA.Blockers.Count;
        var blockersB = sprintB.Blockers.Count;

        var prReviewA = sprintA.WorkItems.Where(workItem => workItem.PrReviewLatencyHours.HasValue).Select(workItem => workItem.PrReviewLatencyHours!.Value).DefaultIfEmpty(0).Average();
        var prReviewB = sprintB.WorkItems.Where(workItem => workItem.PrReviewLatencyHours.HasValue).Select(workItem => workItem.PrReviewLatencyHours!.Value).DefaultIfEmpty(0).Average();

        var escapedA = sprintA.WorkItems.Count(workItem => workItem.IsEscapedDefect);
        var escapedB = sprintB.WorkItems.Count(workItem => workItem.IsEscapedDefect);

        var devCycleA = sprintA.WorkItems.Where(workItem => workItem.DevCycleTimeHours.HasValue).Select(workItem => workItem.DevCycleTimeHours!.Value).DefaultIfEmpty(0).Average();
        var devCycleB = sprintB.WorkItems.Where(workItem => workItem.DevCycleTimeHours.HasValue).Select(workItem => workItem.DevCycleTimeHours!.Value).DefaultIfEmpty(0).Average();

        var metrics = new List<SprintComparisonMetricDto>
        {
            new(
                "Delivered Story Points",
                "pts",
                deliveredA,
                deliveredB,
                deliveredB - deliveredA,
                deliveredB >= deliveredA,
                deliveredB >= deliveredA ? "Positive" : "Negative"
            ),
            new(
                "Say-Do Ratio",
                "%",
                sayDoA,
                sayDoB,
                Math.Round(sayDoB - sayDoA, 1),
                sayDoB >= sayDoA,
                sayDoB >= sayDoA ? "Positive" : "Negative"
            ),
            new(
                "Total Blockers Encountered",
                "blockers",
                blockersA,
                blockersB,
                blockersB - blockersA,
                blockersB <= blockersA,
                blockersB <= blockersA ? "Positive" : "Warning"
            ),
            new(
                "Avg PR Code Review Latency",
                "hours",
                Math.Round(prReviewA, 1),
                Math.Round(prReviewB, 1),
                Math.Round(prReviewB - prReviewA, 1),
                prReviewB <= prReviewA,
                prReviewB <= prReviewA ? "Positive" : "Warning"
            ),
            new(
                "Escaped Defects",
                "bugs",
                escapedA,
                escapedB,
                escapedB - escapedA,
                escapedB <= escapedA,
                escapedB <= escapedA ? "Positive" : "Warning"
            ),
            new(
                "Avg Dev Cycle Execution",
                "hours",
                Math.Round(devCycleA, 1),
                Math.Round(devCycleB, 1),
                Math.Round(devCycleB - devCycleA, 1),
                devCycleB <= devCycleA,
                devCycleB <= devCycleA ? "Positive" : "Neutral"
            )
        };

        var improvementsCount = metrics.Count(metric => metric.IsImprovement);
        var summary = $"Comparison between {sprintA.Name} and {sprintB.Name}: {improvementsCount} of {metrics.Count} engineering metrics demonstrated positive improvement.";

        return new SprintComparisonDto(
            sprintA.Id,
            sprintA.Name,
            sprintB.Id,
            sprintB.Name,
            metrics,
            summary
        );
    }
}
