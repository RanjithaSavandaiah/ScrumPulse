namespace ScrumPulse.Application.Reports;

using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;

public sealed record SprintRecord(Sprint Sprint, IReadOnlyList<WorkItem> Items, IReadOnlyList<Blocker> Blockers, bool HasEnded);

/// <summary>Looks for things that go wrong in more than one sprint, so a squad can talk about the cause.</summary>
public static class SprintPatternFinder
{
    private const int LargeStoryPoints = 13;
    private const int MinItemsForAShare = 4;

    /// <param name="Limit">From here on the pattern is present.</param>
    /// <param name="Close">From here on it is nearly present.</param>
    private sealed record Pattern(
        string Id,
        string Name,
        string Unit,
        double Limit,
        double Close,
        Func<SprintRecord, double?> Measure,
        string Meaning,
        string Question);

    private static readonly Pattern[] Patterns =
    [
        new("mid-sprint-change", "Changes during the sprint", "%", 20, 10,
            sprint => Share(sprint.Items, item => item.CreatedAtUtc >= sprint.Sprint.StartDate.Date.AddDays(1)),
            "of the work items were added after the sprint had started",
            "Who adds work during the sprint, and what would happen if it waited?"),

        new("carry-over", "Overcommitting and carry-over", "%", 20, 10,
            sprint => sprint.HasEnded
                ? Share(sprint.Items, item => item.CompletedAtUtc is not { } done || done >= sprint.Sprint.EndDate.Date.AddDays(1))
                : null,
            "of the work items were not finished in the sprint",
            "What would you leave out if you could only promise what you finished last time?"),

        new("late-finish", "Everything finishes at the end", "%", 50, 35,
            sprint => sprint.HasEnded
                ? Share([.. sprint.Items.Where(item => item.CompletedAtUtc is not null)], item => item.CompletedAtUtc >= StartOfLastTwoDays(sprint.Sprint))
                : null,
            "of the finished work items were finished in the last two days or later",
            "Which story could be finished completely in the first week?"),

        new("unchecked-done", "Done without all checks", "%", 30, 15,
            sprint => Share(
                [.. sprint.Items.Where(item => item is { Status: WorkItemStatus.Done, Origin: WorkItemOrigin.Manual })],
                item => !(item.DodUnitTestsPassed && item.DodPeerReviewCompleted && item.DodStagingVerified)),
            "of the finished work items lack a check of the Definition of Done",
            "Is the check missing, or is the list too long?"),

        new("slow-reviews", "Pull requests wait for a review", "h", 8, 6,
            sprint => sprint.Items.Average(item => item.PrReviewLatencyHours),
            "working hours until a review is done, on average",
            "Would a fixed time for reviews each day help?"),

        new("late-blockers", "Blockers stay open too long", "%", 34, 20,
            sprint => sprint.Blockers.Count == 0 ? null : 100.0 * sprint.Blockers.Count(blocker => blocker.IsSlaBreached) / sprint.Blockers.Count,
            "of the blockers were not solved in time",
            "Who can you call when nobody answers within a day?"),

        new("large-stories", "Stories are too large", "%", 15, 8,
            sprint => Share([.. sprint.Items.Where(item => item.Type == WorkItemType.UserStory)], item => item.StoryPoints >= LargeStoryPoints),
            "of the stories have 13 points or more",
            "Which part of the largest story would a user already notice?"),

        new("escaped-bugs", "Bugs reach production", "%", 8, 4,
            sprint => Share([.. sprint.Items.Where(item => item.Status == WorkItemStatus.Done)], item => item.IsEscapedDefect),
            "of the finished work items are bugs found in production",
            "Which check would have found the last one?")
    ];

    /// <param name="sprints">In order, the first one first.</param>
    public static (int Checked, IReadOnlyList<SprintPatternDto> Found) Find(IReadOnlyList<SprintRecord> sprints)
    {
        var measured = Patterns
            .Select(pattern => (Pattern: pattern, Values: sprints.Select(pattern.Measure).ToList()))
            .Where(result => result.Values.Exists(value => value is not null))
            .ToList();

        return (measured.Count, [.. measured
            .Select(result => Describe(result.Pattern, sprints, result.Values))
            .OfType<SprintPatternDto>()
            .OrderBy(pattern => pattern.State switch { "Recurring" => 0, "Emerging" => 1, _ => 2 })]);
    }

    private static SprintPatternDto? Describe(Pattern pattern, IReadOnlyList<SprintRecord> sprints, List<double?> values)
    {
        double[] known = [.. values.OfType<double>()];
        var present = known.Count(value => value >= pattern.Limit);
        var wasPresentLately = known.TakeLast(2).Any(value => value >= pattern.Limit);

        var state =
            wasPresentLately && present >= 2 && present * 2 >= known.Length ? "Recurring"
            : known[^1] >= pattern.Limit ? "Emerging"
            : wasPresentLately || known[^1] >= pattern.Close ? "Possible"
            : null;

        return state is null ? null : new SprintPatternDto(
            pattern.Id,
            pattern.Name,
            state,
            TrendOf(known),
            pattern.Unit,
            pattern.Limit,
            [.. sprints.Zip(values, (sprint, value) => new PatternValueDto(sprint.Sprint.Name, value is null ? null : Math.Round(value.Value, 1)))],
            pattern.Meaning,
            pattern.Question);
    }

    /// <summary>The last sprint compared with the average of the ones before.</summary>
    private static string? TrendOf(double[] values)
    {
        if (values.Length < 2) return null;

        var before = values[..^1].Average();
        var change = values[^1] - before;

        return Math.Abs(change) <= Math.Max(1, before * 0.1) ? "Steady" : change < 0 ? "Improving" : "Worsening";
    }

    /// <summary>With three items or fewer, a single one would already look like a pattern.</summary>
    private static double? Share(IReadOnlyList<WorkItem> items, Func<WorkItem, bool> isAffected) =>
        items.Count < MinItemsForAShare ? null : 100.0 * items.Count(isAffected) / items.Count;

    private static DateTime StartOfLastTwoDays(Sprint sprint)
    {
        var day = sprint.EndDate.Date;
        while (WorkingHoursCalculator.CountWorkingDays(day, sprint.EndDate) < 2) day = day.AddDays(-1);
        return day;
    }
}
