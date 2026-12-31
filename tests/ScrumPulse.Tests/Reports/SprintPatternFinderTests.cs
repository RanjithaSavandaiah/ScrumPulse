namespace ScrumPulse.Tests.Reports;

using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Reports;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using Xunit;

public class SprintPatternFinderTests
{
    private static readonly DateTime Monday = new(2026, 1, 5, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>A sprint of two weeks with ten items, each finished on the second day.</summary>
    private static SprintRecord Sprint(int number, Action<WorkItem, int>? change = null, bool hasEnded = true, params Blocker[] blockers)
    {
        var start = Monday.AddDays(14 * number);
        var sprint = new Sprint { Name = $"Sprint {number}", StartDate = start, EndDate = start.AddDays(11) };
        var items = Enumerable.Range(0, 10).Select(index =>
        {
            var item = new WorkItem
            {
                Status = WorkItemStatus.Done, Type = WorkItemType.UserStory, StoryPoints = 3, CreatedAtUtc = start.AddDays(-3),
                CompletedAtUtc = start.AddDays(1).AddHours(12), DodUnitTestsPassed = true, DodPeerReviewCompleted = true, DodStagingVerified = true
            };
            change?.Invoke(item, index);
            return item;
        });

        return new SprintRecord(sprint, [.. items], blockers, hasEnded);
    }

    /// <summary>The first <paramref name="affected"/> of the ten items were added on the third day.</summary>
    private static SprintRecord WithLateAdditions(int number, int affected) =>
        Sprint(number, (item, index) => { if (index < affected) item.CreatedAtUtc = Monday.AddDays(14 * number + 2); });

    private static SprintPatternDto? LateAdditions(params int[] affected) =>
        SprintPatternFinder.Find([.. affected.Select((count, number) => WithLateAdditions(number, count))]).Found
            .SingleOrDefault(pattern => pattern.Id == "mid-sprint-change");

    [Theory]
    [InlineData(new[] { 4, 4, 4 }, "Recurring", "Steady")]
    [InlineData(new[] { 6, 5, 3 }, "Recurring", "Improving")]
    [InlineData(new[] { 0, 0, 5 }, "Emerging", "Worsening")]
    [InlineData(new[] { 3 }, "Emerging", null)]
    [InlineData(new[] { 0, 0, 3, 0 }, "Possible", "Improving")]
    [InlineData(new[] { 1, 1, 1 }, "Possible", "Steady")]
    public void State_FollowsHowOftenAndHowRecently(int[] affected, string state, string? trend)
    {
        var pattern = LateAdditions(affected);

        Assert.Equal((state, trend), (pattern?.State, pattern?.Trend));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(5, 5, 0, 0)]
    public void WhatIsOverOrNeverHappened_IsNotReported(params int[] affected) => Assert.Null(LateAdditions(affected));

    [Fact]
    public void HealthySprints_HaveNoPatterns()
    {
        var (patternsChecked, found) = SprintPatternFinder.Find([Sprint(0), Sprint(1)]);

        Assert.Empty(found);
        Assert.Equal(6, patternsChecked);
        Assert.Equal((0, 0), (SprintPatternFinder.Find([]).Checked, SprintPatternFinder.Find([]).Found.Count));
    }

    [Theory]
    [InlineData("carry-over", 30)]
    [InlineData("late-finish", 60)]
    [InlineData("unchecked-done", 40)]
    [InlineData("large-stories", 20)]
    [InlineData("escaped-bugs", 10)]
    public void EachPattern_ShowsItsShare(string id, double expected)
    {
        var end = Monday.AddDays(11);
        var sprint = Sprint(0, (item, index) =>
        {
            switch (id)
            {
                case "carry-over" when index < 2: (item.Status, item.CompletedAtUtc) = (WorkItemStatus.InProgress, null); break;
                case "carry-over" when index == 2: item.CompletedAtUtc = end.AddDays(3); break;
                case "late-finish" when index < 6: item.CompletedAtUtc = end.AddDays(-1).AddHours(10); break;
                case "unchecked-done" when index < 4: item.DodStagingVerified = false; break;
                case "large-stories" when index < 2: item.StoryPoints = 13; break;
                case "escaped-bugs" when index < 1: item.IsEscapedDefect = true; break;
            }
        });

        var pattern = SprintPatternFinder.Find([sprint]).Found.Single(found => found.Id == id);

        Assert.Equal(expected, Assert.Single(pattern.Values).Value);
    }

    [Fact]
    public void SlowReviewsAndLateBlockers_AreFound()
    {
        var sprint = Sprint(
            0,
            (item, _) => (item.PrCreatedAtUtc, item.PrApprovedAtUtc) = (Monday.AddHours(9), Monday.AddDays(2).AddHours(9)),
            blockers: [new Blocker { ResolvedAtUtc = Monday, WasSlaBreachedOnResolution = true }, new Blocker { ResolvedAtUtc = Monday }]);

        var found = SprintPatternFinder.Find([sprint]).Found;

        Assert.Equal("h", found.Single(pattern => pattern.Id == "slow-reviews").Unit);
        Assert.Equal(50, found.Single(pattern => pattern.Id == "late-blockers").Values[0].Value);
    }

    [Fact]
    public void ARunningSprint_IsNotJudgedForWhatIsStillOpen()
    {
        var running = Sprint(1, (item, _) => (item.Status, item.CompletedAtUtc) = (WorkItemStatus.InProgress, null), hasEnded: false);

        Assert.DoesNotContain(SprintPatternFinder.Find([Sprint(0), running]).Found, pattern => pattern.Id is "carry-over" or "late-finish");
    }

    [Fact]
    public void RecurringPatterns_ComeFirst()
    {
        var sprints = Enumerable.Range(0, 3).Select(number => Sprint(number, (item, index) =>
        {
            if (index < 1) item.CreatedAtUtc = Monday.AddDays(14 * number + 2);
            if (index < 4) item.StoryPoints = 13;
        }));

        Assert.Equal(["Recurring", "Possible"], SprintPatternFinder.Find([.. sprints]).Found.Select(pattern => pattern.State));
    }
}
