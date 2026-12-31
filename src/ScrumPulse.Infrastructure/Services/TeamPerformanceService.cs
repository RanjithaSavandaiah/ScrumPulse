namespace ScrumPulse.Infrastructure.Services;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Reports;
using ScrumPulse.Application.Services;
using ScrumPulse.Domain.Enums;

public class TeamPerformanceService(IAppDbContext dbContext, ITenantContext tenantContext) : ITeamPerformanceService
{
    private const int DefaultPerformanceSprintCount = 6;
    private const int MinSprintWindowSize = 1;
    private const int MaxSprintWindowSize = 24;
    private const double TargetTeamMoodBaseline = 4.0;
    private const double MaxTargetPrReviewTurnaroundHours = 8.0;

    public async Task<TeamPerformanceSummaryDto> GetPerformanceSummaryAsync(int sprintCount = DefaultPerformanceSprintCount, CancellationToken cancellationToken = default)
    {
        var snapshots = await GetGrowthTrendAsync(sprintCount, cancellationToken);

        var team = await dbContext.Teams.FirstOrDefaultAsync(candidate => candidate.Id == tenantContext.CurrentTeamId, cancellationToken);
        var teamName = team?.Name ?? "Squad";

        // A sprint that is still running has not delivered yet, so it is shown but not judged.
        var completed = snapshots.Where(snapshot => !snapshot.IsRunning).ToList();

        if (completed.Count == 0)
        {
            return new TeamPerformanceSummaryDto(
                teamName,
                SquadGrade.NotEnoughData,
                0,
                snapshots.Count == 0 ? "There are no completed sprints yet." : $"{snapshots[^1].SprintName} is still running. The grade follows when it has ended.",
                0,
                DateTime.UtcNow,
                [],
                snapshots,
                [],
                new TeamEngagementDto(0, 0, 0, 0, 0, 0, "No Data"),
                [],
                null);
        }

        var metrics = ComputeGrowthMetrics(completed);
        var grade = SquadGrade.Calculate(completed);
        var latest = completed[^1];

        return new TeamPerformanceSummaryDto(
            teamName,
            grade.Grade,
            grade.Score,
            latest.HasCommitment
                ? $"{latest.DeliveredPoints} of {latest.CommittedPoints} story points delivered in {latest.SprintName}."
                : $"{latest.DeliveredPoints} story points delivered in {latest.SprintName}, which had no commitment.",
            completed.Count,
            DateTime.UtcNow,
            metrics,
            snapshots,
            GenerateHighlights(completed, metrics),
            await ComputeEngagementAsync(completed.Count, cancellationToken),
            grade.Parts,
            grade.Limit);
    }

    public async Task<IReadOnlyList<TeamHighlightDto>> GetHighlightsAsync(int sprintCount = DefaultPerformanceSprintCount, CancellationToken cancellationToken = default)
    {
        var completed = (await GetGrowthTrendAsync(sprintCount, cancellationToken)).Where(snapshot => !snapshot.IsRunning).ToList();
        return completed.Count == 0 ? [] : GenerateHighlights(completed, ComputeGrowthMetrics(completed));
    }

    public async Task<IReadOnlyList<SprintGrowthSnapshotDto>> GetGrowthTrendAsync(int sprintCount = 8, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var sprints = await dbContext.Sprints
            .Where(sprint => sprint.StartDate <= now)
            .OrderByDescending(sprint => sprint.StartDate)
            .Take(Math.Clamp(sprintCount, MinSprintWindowSize, MaxSprintWindowSize))
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        if (sprints.Count == 0)
        {
            return [];
        }

        sprints.Reverse(); // Chronological order

        var sprintIds = sprints.Select(sprint => sprint.Id).ToList();

        var workItems = await dbContext.WorkItems
            .Where(workItem => workItem.SprintId.HasValue && sprintIds.Contains(workItem.SprintId.Value))
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var blockers = await dbContext.Blockers
            .Where(blocker => blocker.SprintId.HasValue && sprintIds.Contains(blocker.SprintId.Value))
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var standups = await dbContext.DailyStandups
            .Where(standup => standup.SprintId.HasValue && sprintIds.Contains(standup.SprintId.Value))
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        List<SprintGrowthSnapshotDto> snapshots = [];

        foreach (var sprint in sprints)
        {
            var sprintItems = workItems.Where(workItem => workItem.SprintId == sprint.Id).ToList();
            var sprintBlockers = blockers.Where(blocker => blocker.SprintId == sprint.Id).ToList();
            var sprintStandups = standups.Where(standup => standup.SprintId == sprint.Id).ToList();

            int delivered = sprintItems.Where(workItem => workItem.Status == WorkItemStatus.Done).Sum(workItem => workItem.StoryPoints);
            int committed = sprint.CommittedStoryPoints > 0 ? sprint.CommittedStoryPoints : delivered;
            double sayDo = committed > 0 ? Math.Round((double)delivered / committed * 100, 1) : 0;
            int escaped = sprintItems.Count(workItem => workItem.IsEscapedDefect);
            double avgPr = sprintItems.Where(workItem => workItem.PrReviewLatencyHours.HasValue)
                .Select(workItem => workItem.PrReviewLatencyHours!.Value).DefaultIfEmpty(0).Average();
            int blockersRaised = sprintBlockers.Count;
            int blockersResolved = sprintBlockers.Count(blocker => blocker.IsResolved);
            double mood = sprintStandups.Where(standup => standup.MoodScore > 0)
                .Select(standup => standup.MoodScore).DefaultIfEmpty(0).Average();

            snapshots.Add(new SprintGrowthSnapshotDto(
                sprint.Id, sprint.Name, sprint.StartDate, sprint.EndDate,
                delivered, committed, sayDo, escaped,
                Math.Round(avgPr, 1), blockersRaised, blockersResolved,
                Math.Round(mood, 1),
                HasCommitment: sprint.CommittedStoryPoints > 0,
                FinishedItems: sprintItems.Count(workItem => workItem.Status == WorkItemStatus.Done),
                BlockersInTime: sprintBlockers.Count(blocker => blocker is { IsResolved: true, IsSlaBreached: false }),
                BlockersLate: sprintBlockers.Count(blocker => blocker.IsSlaBreached),
                IsRunning: sprint.EndDate.Date >= now.Date
            ));
        }

        return snapshots;
    }

    private static IReadOnlyList<GrowthMetricDto> ComputeGrowthMetrics(IReadOnlyList<SprintGrowthSnapshotDto> snapshots)
    {
        var latest = snapshots[^1];
        var previous = snapshots.Count > 1 ? snapshots[^2] : latest;

        double velocityGrowth = previous.DeliveredPoints > 0
            ? Math.Round(((double)latest.DeliveredPoints - previous.DeliveredPoints) / previous.DeliveredPoints * 100, 1) : 0;

        double avgSayDo = AverageOf(snapshots.Where(snapshot => snapshot.HasCommitment).Select(snapshot => snapshot.SayDoPercent));

        int totalEscaped = snapshots.Sum(snapshot => snapshot.EscapedDefects);
        int recentEscaped = snapshots.Count >= 3 ? snapshots.Skip(snapshots.Count - 3).Sum(snapshot => snapshot.EscapedDefects) : totalEscaped;

        double latestPr = latest.AvgPrReviewHours;
        double previousPr = previous.AvgPrReviewHours;
        double prImprovement = previousPr > 0 ? Math.Round((previousPr - latestPr) / previousPr * 100, 1) : 0;

        int blockersInTime = snapshots.Sum(snapshot => snapshot.BlockersInTime);
        int judgedBlockers = blockersInTime + snapshots.Sum(snapshot => snapshot.BlockersLate);
        double blockerSla = judgedBlockers > 0 ? Math.Round((double)blockersInTime / judgedBlockers * 100, 1) : 100;

        double avgMood = AverageOf(snapshots.Where(snapshot => snapshot.TeamMoodAvg > 0).Select(snapshot => snapshot.TeamMoodAvg));

        double avgVelocity = Math.Round(snapshots.Average(snapshot => snapshot.DeliveredPoints), 1);
        double prevAvg = snapshots.Count > 1
            ? Math.Round(snapshots.Take(snapshots.Count - 1).Average(snapshot => snapshot.DeliveredPoints), 1)
            : avgVelocity;

        return
        [
            new("Velocity Growth", "Delivery", latest.DeliveredPoints, previous.DeliveredPoints, velocityGrowth,
                GetTrend(velocityGrowth), "SP",
                $"{latest.DeliveredPoints} story points in the last sprint ({FormatDelta(velocityGrowth)})",
                "trending-up"),

            new("Say-Do Predictability", "Commitment", avgSayDo, latest.SayDoPercent, 0,
                avgSayDo >= 85 ? "Up" : avgSayDo >= 70 ? "Stable" : "Down", "%",
                snapshots.Any(snapshot => snapshot.HasCommitment) ? $"{avgSayDo}% of the committed points are delivered" : "No sprint has committed story points",
                "target"),

            new("Quality Score", "Quality", recentEscaped, totalEscaped, recentEscaped == 0 ? 100 : -recentEscaped * 10,
                recentEscaped == 0 ? "Up" : "Down", "defects",
                recentEscaped == 0 ? "No bugs in production lately" : $"{recentEscaped} bugs in production lately",
                "shield"),

            new("PR Review Turnaround", "Efficiency", latestPr, previousPr, prImprovement,
                GetTrend(prImprovement), "hours",
                latestPr > 0 ? $"Reviews take {latestPr}h, {previousPr}h in the sprint before" : "No reviews were recorded",
                "git-pull-request"),

            new("Blocker Resolution SLA", "Risk", blockerSla, 100, blockerSla - 100,
                blockerSla >= 90 ? "Up" : "Down", "%",
                judgedBlockers > 0 ? $"{blockersInTime} of {judgedBlockers} blockers were solved in time" : "No blockers were recorded",
                "shield-alert"),

            new("Team Engagement", "Culture", avgMood, TargetTeamMoodBaseline, avgMood > 0 ? Math.Round((avgMood - TargetTeamMoodBaseline) / TargetTeamMoodBaseline * 100, 1) : 0,
                avgMood >= TargetTeamMoodBaseline ? "Up" : "Down", "/5",
                avgMood > 0 ? $"Mood is {avgMood}/5" : "Nobody recorded a mood",
                "heart"),

            new("Avg Sprint Velocity", "Capacity", avgVelocity, prevAvg,
                prevAvg > 0 ? Math.Round((avgVelocity - prevAvg) / prevAvg * 100, 1) : 0,
                avgVelocity >= prevAvg ? "Up" : "Stable", "SP/sprint",
                $"{avgVelocity} story points per sprint on average",
                "bar-chart"),

            new("Commitment Consistency", "Maturity", latest.CommittedPoints, previous.CommittedPoints,
                previous.CommittedPoints > 0 ? Math.Round(((double)latest.CommittedPoints - previous.CommittedPoints) / previous.CommittedPoints * 100, 1) : 0,
                Math.Abs(latest.CommittedPoints - previous.CommittedPoints) <= 5 ? "Stable" : "Up", "SP",
                $"{latest.CommittedPoints} story points committed, {previous.CommittedPoints} the sprint before",
                "activity")
        ];
    }

    private static IReadOnlyList<TeamHighlightDto> GenerateHighlights(
        IReadOnlyList<SprintGrowthSnapshotDto> snapshots,
        IReadOnlyList<GrowthMetricDto> metrics)
    {
        List<TeamHighlightDto> highlights = [];

        var velocityMetric = metrics.First(metric => metric.MetricName == "Velocity Growth");
        if (velocityMetric.DeltaPercent > 0)
            highlights.Add(new("rocket", "Delivery", $"{velocityMetric.DeltaPercent}% more story points than in the sprint before.", "Positive"));
        else if (velocityMetric.DeltaPercent == 0 && velocityMetric.CurrentValue > 0)
            highlights.Add(new("bar-chart", "Delivery", $"{velocityMetric.CurrentValue} story points, the same as in the sprint before.", "Positive"));

        var sayDoMetric = metrics.First(metric => metric.MetricName == "Say-Do Predictability");
        if (sayDoMetric.CurrentValue >= 80)
            highlights.Add(new("target", "Predictability", $"{sayDoMetric.CurrentValue}% of the committed points were delivered.", "Positive"));

        var qualityMetric = metrics.First(metric => metric.MetricName == "Quality Score");
        if (qualityMetric.CurrentValue == 0 && snapshots.Any(snapshot => snapshot.FinishedItems > 0))
            highlights.Add(new("shield-check", "Quality", "No bugs in production lately.", "Positive"));

        var prMetric = metrics.First(metric => metric.MetricName == "PR Review Turnaround");
        if (prMetric.CurrentValue is > 0 and <= MaxTargetPrReviewTurnaroundHours)
            highlights.Add(new("zap", "Engineering", $"Pull requests are reviewed within {prMetric.CurrentValue} hours.", "Positive"));

        var blockerMetric = metrics.First(metric => metric.MetricName == "Blocker Resolution SLA");
        if (blockerMetric.CurrentValue >= 90 && snapshots.Any(snapshot => snapshot.BlockersInTime > 0))
            highlights.Add(new("check-circle", "Risk", $"{blockerMetric.CurrentValue}% of blockers were solved in time.", "Positive"));

        var engagementMetric = metrics.First(metric => metric.MetricName == "Team Engagement");
        if (engagementMetric.CurrentValue >= TargetTeamMoodBaseline)
            highlights.Add(new("heart", "Culture", $"The mood in the standups is {engagementMetric.CurrentValue} out of 5.", "Positive"));

        if (snapshots.Count >= 4)
            highlights.Add(new("trending-up", "Maturity", $"Based on {snapshots.Count} sprints.", "Positive"));

        if (highlights.Count < 3 && snapshots.Count >= 2)
        {
            var latest = snapshots[^1];
            highlights.Add(new("sparkles", "Growth", $"{latest.DeliveredPoints} story points in {latest.SprintName}, {latest.SayDoPercent}% of the commitment.", "Neutral"));
        }

        return highlights;
    }

    private async Task<TeamEngagementDto> ComputeEngagementAsync(int sprintCount, CancellationToken cancellationToken)
    {
        int kudosCount = await dbContext.KudosCards.AsNoTracking().CountAsync(cancellationToken);

        int techTalksCount = await dbContext.TechTalkLogs.AsNoTracking().CountAsync(cancellationToken);

        int techDebtResolved = await dbContext.TechDebtItems
            .AsNoTracking()
            .CountAsync(techDebt => techDebt.Status == TechDebtStatus.Resolved, cancellationToken);

        var moodScores = await dbContext.DailyStandups
            .AsNoTracking()
            .Where(standup => standup.MoodScore > 0)
            .Select(standup => standup.MoodScore)
            .ToListAsync(cancellationToken);

        double avgMood = moodScores.Count > 0 ? Math.Round(moodScores.Average(), 1) : 0;
        double kudosPerSprint = Math.Round((double)kudosCount / sprintCount, 1);
        double talksPerSprint = Math.Round((double)techTalksCount / sprintCount, 1);

        string grade = avgMood >= 4.2 && kudosPerSprint >= 2 ? "Excellent"
            : avgMood >= 3.8 ? "Good"
            : avgMood >= 3.2 ? "Fair"
            : avgMood > 0 ? "Needs Attention"
            : "No Data";

        return new TeamEngagementDto(avgMood, kudosCount, techTalksCount, techDebtResolved, kudosPerSprint, talksPerSprint, grade);
    }

    private static double AverageOf(IEnumerable<double> values) => Math.Round(values.DefaultIfEmpty(0).Average(), 1);

    private static string GetTrend(double delta) => delta > 2 ? "Up" : delta < -2 ? "Down" : "Stable";
    private static string FormatDelta(double delta) => delta > 0 ? $"+{delta}%" : delta < 0 ? $"{delta}%" : "stable";
}
