namespace ScrumPulse.Tests.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Services;
using Xunit;

/// <summary>Scores and labels at each end of their range.</summary>
public sealed class SprintMetricsRangeTests : IDisposable
{
    // A Monday, so working-hour calculations stay exact.
    private static readonly DateTime Monday = new(2025, 1, 6, 9, 0, 0, DateTimeKind.Utc);

    private readonly AppDbContext _dbContext = new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"ranges-{Guid.NewGuid()}").Options);

    public void Dispose() => _dbContext.Dispose();

    private async Task<Sprint> AddSprintAsync(int committed = 0, Guid? teamId = null, string name = "Sprint")
    {
        var sprint = new Sprint { Id = Guid.NewGuid(), Name = name, StartDate = Monday, EndDate = Monday.AddDays(4), CommittedStoryPoints = committed, TeamId = teamId };
        _dbContext.Add(sprint);
        await _dbContext.SaveChangesAsync();
        return sprint;
    }

    private async Task<Dictionary<string, (int Score, string Status)>> FactorsAsync(Guid sprintId) =>
        (await new MetricsCalculatorService(_dbContext).CalculateSprintHealthAsync(sprintId)).Factors.ToDictionary(factor => factor.Dimension, factor => (factor.Score, factor.Status));

    [Theory]
    [InlineData(10, 100, "Optimal")]
    [InlineData(7, 70, "Moderate")]
    [InlineData(2, 20, "At Risk")]
    public async Task Delivery_IsScoredAgainstTheCommitment(int delivered, int score, string status)
    {
        var sprint = await AddSprintAsync(committed: 10);
        _dbContext.Add(new WorkItem { SprintId = sprint.Id, StoryPoints = delivered, Status = WorkItemStatus.Done });
        await _dbContext.SaveChangesAsync();

        Assert.Equal((score, status), (await FactorsAsync(sprint.Id))["Velocity & Commitment"]);
    }

    [Theory]
    [InlineData(1, 80, "Optimal")]
    [InlineData(2, 60, "Moderate")]
    [InlineData(4, 20, "Critical")]
    public async Task OpenBlockers_LowerTheScore(int open, int score, string status)
    {
        var sprint = await AddSprintAsync();
        for (var index = 0; index < open; index++) _dbContext.Add(new Blocker { Title = "B", SprintId = sprint.Id, RaisedAtUtc = DateTime.UtcNow, SlaHoursLimit = 24 });
        await _dbContext.SaveChangesAsync();

        Assert.Equal((score, status), (await FactorsAsync(sprint.Id))["Blocker Management & SLAs"]);
    }

    [Theory]
    [InlineData(2, 100, "Optimal")]
    [InlineData(6, 80, "Optimal")]
    [InlineData(24 + 2, 50, "Needs Improvement")]
    [InlineData(72, 25, "Bottleneck")]
    public async Task SlowReviews_LowerTheScore(int elapsedHours, int score, string status)
    {
        var sprint = await AddSprintAsync();
        _dbContext.Add(new WorkItem { SprintId = sprint.Id, PrCreatedAtUtc = Monday, PrApprovedAtUtc = Monday.AddHours(elapsedHours) });
        await _dbContext.SaveChangesAsync();

        Assert.Equal((score, status), (await FactorsAsync(sprint.Id))["PR Code Review Latency"]);
    }

    [Theory]
    [InlineData(5, "High Morale")]
    [InlineData(3, "Steady")]
    [InlineData(1, "Burnout Risk")]
    public async Task Mood_IsLabelled(int mood, string status)
    {
        var sprint = await AddSprintAsync();
        _dbContext.Add(new DailyStandup { SprintId = sprint.Id, MoodScore = mood });
        await _dbContext.SaveChangesAsync();

        Assert.Equal(status, (await FactorsAsync(sprint.Id))["Team Morale & Flow"].Status);
    }

    [Theory]
    [InlineData(0, 100, "Good")]
    [InlineData(1, 50, "Warning")]
    [InlineData(3, 0, "High Risk")]
    public async Task EscapedDefects_LowerTheScore(int escaped, int score, string status)
    {
        var sprint = await AddSprintAsync();
        for (var index = 0; index < escaped; index++) _dbContext.Add(new WorkItem { SprintId = sprint.Id, Type = WorkItemType.Bug, IsEscapedDefect = true });
        await _dbContext.SaveChangesAsync();

        Assert.Equal((score, status), (await FactorsAsync(sprint.Id))["Quality Gates & Defect Containment"]);
    }

    [Fact]
    public async Task OverallGrade_FallsAsProblemsAddUp()
    {
        var service = new MetricsCalculatorService(_dbContext);
        var sprint = await AddSprintAsync(committed: 10);
        var item = new WorkItem { SprintId = sprint.Id, StoryPoints = 10, Status = WorkItemStatus.Done };
        _dbContext.Add(item);
        await _dbContext.SaveChangesAsync();
        Assert.Equal("Optimal", (await service.CalculateSprintHealthAsync(sprint.Id)).HealthGrade);

        item.StoryPoints = 2;
        await _dbContext.SaveChangesAsync();
        Assert.Equal("Good", (await service.CalculateSprintHealthAsync(sprint.Id)).HealthGrade);

        for (var index = 0; index < 2; index++) _dbContext.Add(new Blocker { Title = "B", SprintId = sprint.Id, RaisedAtUtc = DateTime.UtcNow, SlaHoursLimit = 24 });
        _dbContext.Add(new WorkItem { SprintId = sprint.Id, StoryPoints = 0, Type = WorkItemType.Bug, IsEscapedDefect = true });
        await _dbContext.SaveChangesAsync();
        Assert.Equal("Needs Attention", (await service.CalculateSprintHealthAsync(sprint.Id)).HealthGrade);

        for (var index = 0; index < 5; index++) _dbContext.Add(new Blocker { Title = "B", SprintId = sprint.Id, RaisedAtUtc = DateTime.UtcNow, SlaHoursLimit = 24 });
        _dbContext.Add(new DailyStandup { SprintId = sprint.Id, MoodScore = 1 });
        await _dbContext.SaveChangesAsync();
        Assert.Equal("At Risk", (await service.CalculateSprintHealthAsync(sprint.Id)).HealthGrade);
    }

    [Fact]
    public async Task UnknownSprint_GivesEmptyResultsRatherThanAnError()
    {
        _dbContext.Add(new TeamMember { Name = "Anna" });
        await _dbContext.SaveChangesAsync();
        var service = new MetricsCalculatorService(_dbContext);

        Assert.Equal(("Sprint", 0, 0d), await Shape(service.CalculateSprintCapacityAsync(Guid.NewGuid())));
        Assert.Equal("Active Sprint", (await service.CalculateSprintHealthAsync(Guid.NewGuid())).SprintName);
        Assert.Equal(("Sprint", 0), ((await service.GenerateExecutiveReportAsync(Guid.NewGuid())) is var report ? (report.SprintName, report.SayDoRatioPercentage) : default));
        Assert.Empty((await service.GetVelocityTrendAsync()).Sprints);
        Assert.Equal(0, MetricsCalculatorService.CalculateWorkingDays(Monday, Monday.AddDays(-1)));

        static async Task<(string, int, double)> Shape(Task<SprintCapacityDto> capacity) =>
            (await capacity) is var result ? (result.SprintName, result.TotalWorkingDays, result.TotalAvailableHours) : default;
    }

    [Fact]
    public async Task Capacity_UsesTheSprintsOwnSquadAndRoleShare()
    {
        var teamId = Guid.NewGuid();
        var sprint = await AddSprintAsync(teamId: teamId);
        var service = new MetricsCalculatorService(_dbContext);
        _dbContext.Add(new TeamMember { Name = "No squad", Role = RoleType.Developer });
        await _dbContext.SaveChangesAsync();
        Assert.Equal("No squad", Assert.Single((await service.CalculateSprintCapacityAsync(sprint.Id)).MemberBreakdown).MemberName);

        _dbContext.AddRange(
            new TeamMember { Name = "Developer", Role = RoleType.Developer, TeamId = teamId },
            new TeamMember { Name = "Lead", Role = RoleType.Cdl, TeamId = teamId },
            new TeamMember { Name = "Master", Role = RoleType.ScrumMaster, TeamId = teamId },
            new TeamMember { Name = "Owner", Role = RoleType.ProductOwner, TeamId = teamId });
        await _dbContext.SaveChangesAsync();

        var hours = (await service.CalculateSprintCapacityAsync(sprint.Id)).MemberBreakdown.ToDictionary(member => member.MemberName, member => member.AvailableHours);

        Assert.Equal(["Developer", "Lead", "Master"], hours.Keys.Order());
        Assert.True(hours["Lead"] < hours["Developer"] && hours["Master"] < hours["Developer"]);
    }

    [Fact]
    public async Task Capacity_CountsOnlyTheLeaveDaysInsideTheSprint()
    {
        var teamId = Guid.NewGuid();
        var sprint = await AddSprintAsync(teamId: teamId);
        sprint.EndDate = Monday.AddDays(11);
        var firstDay = new TeamMember { Name = "First day", Role = RoleType.Developer, TeamId = teamId };
        var longHoliday = new TeamMember { Name = "Long holiday", Role = RoleType.Developer, TeamId = teamId };
        _dbContext.AddRange(
            firstDay,
            longHoliday,
            new TeamLeave { TeamMemberId = firstDay.Id, StartDate = Monday.Date, EndDate = Monday.Date },
            new TeamLeave { TeamMemberId = longHoliday.Id, StartDate = Monday.AddDays(10), EndDate = Monday.AddDays(25) });
        await _dbContext.SaveChangesAsync();

        var capacity = await new MetricsCalculatorService(_dbContext).CalculateSprintCapacityAsync(sprint.Id);

        Assert.Equal([("First day", 1d), ("Long holiday", 2d)], capacity.MemberBreakdown.Select(member => (member.MemberName, member.LeaveDays)).Order());
        Assert.Equal(3, capacity.TotalLeaveDays);
    }

    [Fact]
    public async Task Comparison_NamesImprovementsAndSetbacks()
    {
        var strong = await AddSprintAsync(10, name: "Strong");
        var weak = await AddSprintAsync(10, name: "Weak");
        var empty = await AddSprintAsync(name: "Empty");
        _dbContext.AddRange(
            new WorkItem { SprintId = strong.Id, StoryPoints = 10, Status = WorkItemStatus.Done, PickedUpAtUtc = Monday, PrCreatedAtUtc = Monday.AddHours(1), PrApprovedAtUtc = Monday.AddHours(2) },
            new WorkItem { SprintId = weak.Id, StoryPoints = 2, Status = WorkItemStatus.Done, IsEscapedDefect = true, PickedUpAtUtc = Monday, PrCreatedAtUtc = Monday.AddHours(5), PrApprovedAtUtc = Monday.AddDays(2) },
            new Blocker { Title = "B", SprintId = weak.Id });
        await _dbContext.SaveChangesAsync();
        var service = new MetricsCalculatorService(_dbContext);

        Assert.All((await service.CompareSprintsAsync(strong.Id, weak.Id)).Metrics, metric => Assert.False(metric.IsImprovement, metric.MetricName));
        Assert.All((await service.CompareSprintsAsync(weak.Id, strong.Id)).Metrics, metric => Assert.True(metric.IsImprovement, metric.MetricName));
        Assert.NotEmpty((await service.CompareSprintsAsync(empty.Id, empty.Id)).ComparisonSummary);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.CompareSprintsAsync(strong.Id, Guid.NewGuid()));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.CompareSprintsAsync(Guid.NewGuid(), strong.Id));
    }

    [Fact]
    public async Task ExecutiveReport_AveragesEveryStageOfFinishedWork()
    {
        var sprint = await AddSprintAsync();
        _dbContext.AddRange(
            new WorkItem
            {
                SprintId = sprint.Id, StoryPoints = 3, Status = WorkItemStatus.Done, CreatedAtUtc = Monday, PickedUpAtUtc = Monday.AddHours(1), PrCreatedAtUtc = Monday.AddHours(3),
                PrApprovedAtUtc = Monday.AddHours(4), PrMergedAtUtc = Monday.AddHours(5), QaStartedAtUtc = Monday.AddHours(5), CompletedAtUtc = Monday.AddHours(7)
            },
            new WorkItem { SprintId = sprint.Id, StoryPoints = 2, Status = WorkItemStatus.InProgress },
            new Blocker { Title = "B", SprintId = sprint.Id, RaisedAtUtc = Monday, ResolvedAtUtc = Monday.AddHours(2), BlockedHours = 2 });
        await _dbContext.SaveChangesAsync();

        var report = await new MetricsCalculatorService(_dbContext).GenerateExecutiveReportAsync(sprint.Id);

        Assert.Equal((1d, 2d, 1d, 1d, 2d, 7d), (report.AvgPickupLatencyHours, report.AvgDevTimeHours, report.AvgPrReviewHours, report.AvgPrMergeHours, report.AvgQaTestingHours, report.AvgTotalCycleTimeHours));
        Assert.Equal((0, 2), (report.SayDoRatioPercentage, report.InFlightPoints));
    }
}
