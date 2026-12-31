namespace ScrumPulse.Tests.Services;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Services;
using Xunit;

public class TeamPerformanceServiceBranchTests
{
    private static AppDbContext Db() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"perf-branches-{Guid.NewGuid()}")
            .Options);

    // A Monday morning, so review hours fall inside one working day and stay exact.
    private static readonly DateTime ReviewStart = new(2025, 1, 6, 9, 0, 0, DateTimeKind.Utc);

    private static Sprint AddSprint(AppDbContext dbContext, int index, int committed, int delivered, int escaped = 0,
        double prHours = 2, int moodScore = 5, int blockers = 0, int resolved = 0)
    {
        var sprint = new Sprint
        {
            Id = Guid.NewGuid(),
            Name = $"Sprint {index}",
            StartDate = DateTime.UtcNow.AddDays(-100 + index * 14),
            EndDate = DateTime.UtcNow.AddDays(-87 + index * 14),
            CommittedStoryPoints = committed
        };
        dbContext.Sprints.Add(sprint);

        if (delivered > 0)
        {
            dbContext.WorkItems.Add(new WorkItem
            {
                Id = Guid.NewGuid(), Title = "Done", SprintId = sprint.Id, Status = WorkItemStatus.Done,
                StoryPoints = delivered, PrCreatedAtUtc = ReviewStart, PrApprovedAtUtc = ReviewStart.AddHours(prHours)
            });
        }

        for (var currentIndex = 0; currentIndex < escaped; currentIndex++)
        {
            dbContext.WorkItems.Add(new WorkItem
            {
                // Zero points: the entity defaults to 3, which would inflate the delivered total.
                Id = Guid.NewGuid(), Title = "Escaped", SprintId = sprint.Id, Status = WorkItemStatus.Done, StoryPoints = 0,
                Type = WorkItemType.Bug, IsEscapedDefect = true
            });
        }

        for (var currentIndex = 0; currentIndex < blockers; currentIndex++)
        {
            dbContext.Blockers.Add(new Blocker
            {
                Id = Guid.NewGuid(), Title = "B", SprintId = sprint.Id, RaisedAtUtc = ReviewStart, ResolvedAtUtc = currentIndex < resolved ? ReviewStart.AddHours(1) : null
            });
        }

        dbContext.DailyStandups.Add(new DailyStandup
        {
            Id = Guid.NewGuid(), SprintId = sprint.Id, TeamMemberId = Guid.NewGuid(),
            StandupDate = sprint.StartDate, MoodScore = moodScore
        });

        return sprint;
    }

    [Fact]
    public async Task SingleSprint_HasStableVelocity_AndConsistentDeliveryHighlight()
    {
        using var dbContext = Db();
        AddSprint(dbContext, 1, committed: 20, delivered: 20);
        await dbContext.SaveChangesAsync();

        var summary = await new TeamPerformanceService(dbContext, new TenantContext()).GetPerformanceSummaryAsync(6);

        var velocity = summary.Metrics.Single(metric => metric.MetricName == "Velocity Growth");
        Assert.Equal(0, velocity.DeltaPercent);
        Assert.Equal("Stable", velocity.TrendDirection);
        Assert.Contains("stable", velocity.ClientLabel);
        Assert.Contains(summary.Highlights, highlight => highlight.Statement.StartsWith("20 story points, the same"));
        Assert.Equal(1, summary.SprintsAnalyzed);
    }

    [Fact]
    public async Task StrongTeam_EarnsTopGradeAndMaturityHighlight()
    {
        using var dbContext = Db();
        for (var index = 1; index <= 4; index++)
        {
            AddSprint(dbContext, index, committed: 20 + index, delivered: 20 + index * 2, blockers: 2, resolved: 2);
        }
        dbContext.KudosCards.AddRange(Enumerable.Range(0, 10).Select(_ => new KudosCard { Id = Guid.NewGuid() }));
        await dbContext.SaveChangesAsync();

        var summary = await new TeamPerformanceService(dbContext, new TenantContext()).GetPerformanceSummaryAsync(6);

        Assert.Equal("A+", summary.PerformanceGrade);
        Assert.StartsWith("28 of 24 story points delivered in ", summary.Headline);
        Assert.Contains(summary.Highlights, highlight => highlight.Category == "Maturity");
        Assert.Contains(summary.Highlights, highlight => highlight.Category == "Quality");
        Assert.Contains(summary.Highlights, highlight => highlight.Category == "Risk");
        Assert.Contains(summary.Highlights, highlight => highlight.Category == "Culture");
        Assert.Equal("Excellent", summary.Engagement.EngagementGrade);
    }

    [Fact]
    public async Task StrugglingTeam_GetsTheLowestGrade()
    {
        using var dbContext = Db();
        AddSprint(dbContext, 1, committed: 40, delivered: 30, escaped: 2, prHours: 20, moodScore: 2, blockers: 4, resolved: 1);
        AddSprint(dbContext, 2, committed: 50, delivered: 10, escaped: 3, prHours: 30, moodScore: 2, blockers: 4, resolved: 1);
        await dbContext.SaveChangesAsync();

        var summary = await new TeamPerformanceService(dbContext, new TenantContext()).GetPerformanceSummaryAsync(6);

        Assert.Equal("D", summary.PerformanceGrade);
        Assert.StartsWith("10 of 50 story points delivered in ", summary.Headline);
        Assert.Contains(summary.Highlights, highlight => highlight.Category == "Growth" && highlight.Sentiment == "Neutral");
        Assert.Equal("Down", summary.Metrics.Single(metric => metric.MetricName == "Velocity Growth").TrendDirection);
        Assert.Equal("Down", summary.Metrics.Single(metric => metric.MetricName == "Quality Score").TrendDirection);
        Assert.Equal("Down", summary.Metrics.Single(metric => metric.MetricName == "PR Review Turnaround").TrendDirection);
        Assert.Equal("Up", summary.Metrics.Single(metric => metric.MetricName == "Commitment Consistency").TrendDirection);
        Assert.Equal("Needs Attention", summary.Engagement.EngagementGrade);
    }

    [Theory]
    [InlineData(4, 4, "Good")]
    [InlineData(3, 4, "Fair")]
    [InlineData(3, 3, "Needs Attention")]
    public async Task EngagementGrade_FollowsAverageMood(int firstMood, int secondMood, string expected)
    {
        using var dbContext = Db();
        AddSprint(dbContext, 1, committed: 20, delivered: 20, moodScore: firstMood);
        AddSprint(dbContext, 2, committed: 20, delivered: 20, moodScore: secondMood);
        await dbContext.SaveChangesAsync();

        var summary = await new TeamPerformanceService(dbContext, new TenantContext()).GetPerformanceSummaryAsync(6);

        Assert.Equal(expected, summary.Engagement.EngagementGrade);
    }

    [Fact]
    public async Task RunningAndFutureSprints_AreNotJudged()
    {
        using var dbContext = Db();
        AddSprint(dbContext, 1, committed: 20, delivered: 20);
        dbContext.Sprints.AddRange(
            new Sprint { Name = "Running", StartDate = DateTime.UtcNow.AddDays(-2), EndDate = DateTime.UtcNow.AddDays(5), CommittedStoryPoints = 40 },
            new Sprint { Name = "Planned", StartDate = DateTime.UtcNow.AddDays(6), EndDate = DateTime.UtcNow.AddDays(19), CommittedStoryPoints = 40 });
        await dbContext.SaveChangesAsync();

        var summary = await new TeamPerformanceService(dbContext, new TenantContext()).GetPerformanceSummaryAsync(6);

        Assert.Equal(("A+", 100, 1), (summary.PerformanceGrade, summary.OverallScore, summary.SprintsAnalyzed));
        Assert.Equal(["Sprint 1", "Running"], summary.SprintSnapshots.Select(sprint => sprint.SprintName));
        Assert.StartsWith("20 of 20", summary.Headline);
    }

    [Fact]
    public async Task WithoutCommitmentReviewsBlockersAndMoods_NothingIsMadeUp()
    {
        using var dbContext = Db();
        dbContext.Sprints.Add(new Sprint { Name = "Old", StartDate = DateTime.UtcNow.AddDays(-20), EndDate = DateTime.UtcNow.AddDays(-7) });
        await dbContext.SaveChangesAsync();

        var summary = await new TeamPerformanceService(dbContext, new TenantContext()).GetPerformanceSummaryAsync(6);

        Assert.Equal(("N/A", 0), (summary.PerformanceGrade, summary.OverallScore));
        Assert.Contains("had no commitment", summary.Headline);
        Assert.All(summary.GradeParts, part => Assert.Null(part.Score));
        Assert.Equal("No Data", summary.Engagement.EngagementGrade);
        Assert.DoesNotContain(summary.Highlights, highlight => highlight.Category is "Quality" or "Engineering" or "Risk" or "Culture");
    }

    [Fact]
    public async Task Highlights_EmptyWithoutSprints_AndPopulatedWithThem()
    {
        using var dbContext = Db();
        var service = new TeamPerformanceService(dbContext, new TenantContext());

        Assert.Empty(await service.GetHighlightsAsync());

        AddSprint(dbContext, 1, committed: 10, delivered: 12);
        AddSprint(dbContext, 2, committed: 10, delivered: 15);
        await dbContext.SaveChangesAsync();

        Assert.Contains(await service.GetHighlightsAsync(), highlight => highlight.Category == "Delivery");
    }

    [Fact]
    public async Task Summary_CarriesTheRequestingSquadsName()
    {
        using var dbContext = Db();
        var mine = new Team { Id = Guid.NewGuid(), Name = "Mine", IsActive = true };
        dbContext.AddRange(new Team { Name = "Somebody else", IsActive = true }, mine);
        await dbContext.SaveChangesAsync();

        Assert.Equal("Mine", (await new TeamPerformanceService(dbContext, new TenantContext { CurrentTeamId = mine.Id }).GetPerformanceSummaryAsync()).TeamName);
        Assert.Equal("Squad", (await new TeamPerformanceService(dbContext, new TenantContext()).GetPerformanceSummaryAsync()).TeamName);
    }
}
