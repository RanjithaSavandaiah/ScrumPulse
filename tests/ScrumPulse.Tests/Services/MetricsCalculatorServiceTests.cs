namespace ScrumPulse.Tests.Services;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Services;
using Xunit;

public partial class MetricsCalculatorServiceTests
{
    private AppDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: $"ScrumPulse_TestDb_{Guid.NewGuid()}")
            .Options;

        return new AppDbContext(options);
    }

    [Fact]
    public async Task CalculateSprintCapacityAsync_DeductsLeaveDaysAndComputesPointsCorrectly()
    {
        using var dbContext = CreateInMemoryDbContext();
        var sprintId = Guid.NewGuid();
        var sprint = new Sprint
        {
            Id = sprintId,
            Name = "Test Sprint 1",
            StartDate = new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2026, 8, 14, 0, 0, 0, DateTimeKind.Utc),
            CommittedStoryPoints = 30
        };
        dbContext.Sprints.Add(sprint);

        var memberId = Guid.NewGuid();
        var member = new TeamMember
        {
            Id = memberId,
            Name = "John Developer",
            Role = RoleType.Developer,
            IsActive = true
        };
        dbContext.TeamMembers.Add(member);

        // 2 days approved leave
        var leave = new TeamLeave
        {
            Id = Guid.NewGuid(),
            TeamMemberId = memberId,
            StartDate = new DateTime(2026, 8, 3, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2026, 8, 4, 0, 0, 0, DateTimeKind.Utc),
            IsApproved = true
        };
        dbContext.TeamLeaves.Add(leave);
        await dbContext.SaveChangesAsync();

        var service = new MetricsCalculatorService(dbContext);

        var capacity = await service.CalculateSprintCapacityAsync(sprintId);

        Assert.NotNull(capacity);
        Assert.Equal(sprintId, capacity.SprintId);
        Assert.Equal("Test Sprint 1", capacity.SprintName);
        Assert.Equal(1, capacity.TotalTeamMembers);
        Assert.Equal(2, capacity.TotalLeaveDays);
        Assert.True(capacity.TotalAvailableHours > 0);
        Assert.True(capacity.RecommendedStoryPoints > 0);
        Assert.Single(capacity.MemberBreakdown);
        Assert.Equal(2, capacity.MemberBreakdown[0].LeaveDays);
    }

    [Fact]
    public void CalculateWorkingDays_August31ToSeptember11_ReturnsExact10WorkingDays()
    {
        var start = new DateTime(2026, 8, 31, 0, 0, 0, DateTimeKind.Utc); // Monday
        var end = new DateTime(2026, 9, 11, 0, 0, 0, DateTimeKind.Utc);   // Friday

        int workingDays = MetricsCalculatorService.CalculateWorkingDays(start, end);

        Assert.Equal(10, workingDays);
    }

    [Fact]
    public async Task CalculateSprintCapacityAsync_With8Point5DailyHours_Computes85HoursPerDeveloper()
    {
        using var dbContext = CreateInMemoryDbContext();
        var sprintId = Guid.NewGuid();
        var sprint = new Sprint
        {
            Id = sprintId,
            Name = "Sprint 2",
            StartDate = new DateTime(2026, 8, 31, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2026, 9, 11, 0, 0, 0, DateTimeKind.Utc),
            DailyWorkingHours = 8.5,
            CommittedStoryPoints = 30
        };
        dbContext.Sprints.Add(sprint);

        var member = new TeamMember
        {
            Id = Guid.NewGuid(),
            Name = "Karin",
            Role = RoleType.Developer,
            IsActive = true
        };
        dbContext.TeamMembers.Add(member);
        await dbContext.SaveChangesAsync();

        var service = new MetricsCalculatorService(dbContext);

        var capacity = await service.CalculateSprintCapacityAsync(sprintId);

        Assert.NotNull(capacity);
        Assert.Single(capacity.MemberBreakdown);
        Assert.Equal(10, capacity.MemberBreakdown[0].WorkingDays);
        Assert.Equal(85.0, capacity.MemberBreakdown[0].AvailableHours);
        Assert.Equal(85.0, capacity.TotalAvailableHours);
    }

    [Fact]
    public async Task CalculateSprintHealthAsync_ComputesCompositeScoreAndFactors()
    {
        using var dbContext = CreateInMemoryDbContext();
        var sprintId = Guid.NewGuid();
        var sprint = new Sprint { Id = sprintId, Name = "Sprint 10", CommittedStoryPoints = 20 };
        dbContext.Sprints.Add(sprint);

        var item = new WorkItem
        {
            Id = Guid.NewGuid(),
            SprintId = sprintId,
            Status = WorkItemStatus.Done,
            StoryPoints = 20,
            Title = "Story Done",
            PrCreatedAtUtc = DateTime.UtcNow.AddHours(-3.5),
            PrApprovedAtUtc = DateTime.UtcNow,
            IsEscapedDefect = false
        };
        dbContext.WorkItems.Add(item);

        var standup = new DailyStandup
        {
            Id = Guid.NewGuid(),
            SprintId = sprintId,
            TeamMemberId = Guid.NewGuid(),
            MoodScore = 5,
            StandupDate = DateTime.UtcNow,
            YesterdaySummary = "Done",
            TodayPlan = "Next"
        };
        dbContext.DailyStandups.Add(standup);
        await dbContext.SaveChangesAsync();

        var service = new MetricsCalculatorService(dbContext);

        var health = await service.CalculateSprintHealthAsync(sprintId);

        Assert.NotNull(health);
        Assert.Equal(sprintId, health.SprintId);
        Assert.True(health.OverallScore >= 80, $"Expected high score for clean sprint, got {health.OverallScore}");
        Assert.Equal("Optimal", health.HealthGrade);
        Assert.Equal(6, health.Factors.Count);
    }

    [Theory]
    [InlineData(12, 100, "Balanced")]
    [InlineData(13, 75, "Tight")]
    [InlineData(15, 50, "Stretched")]
    [InlineData(30, 25, "Overcommitted")]
    [InlineData(0, 100, "Not Measured")]
    public async Task CalculateSprintHealthAsync_ScoresCommitmentAgainstCapacity(int committed, int expectedScore, string expectedStatus)
    {
        using var dbContext = CreateInMemoryDbContext();
        var monday = new DateTime(2026, 9, 7, 0, 0, 0, DateTimeKind.Utc);

        // One developer for ten working days at eight hours is 80 hours, or 12 points at 6.5 hours each.
        var sprint = new Sprint
        {
            Id = Guid.NewGuid(),
            Name = "Sprint",
            StartDate = monday,
            EndDate = monday.AddDays(11),
            DailyWorkingHours = 8,
            CommittedStoryPoints = committed
        };
        dbContext.Sprints.Add(sprint);
        dbContext.TeamMembers.Add(new TeamMember { Id = Guid.NewGuid(), Name = "Dev", Role = RoleType.Developer });
        await dbContext.SaveChangesAsync();

        var health = await new MetricsCalculatorService(dbContext).CalculateSprintHealthAsync(sprint.Id);

        var factor = Assert.Single(health.Factors, candidate => candidate.Dimension == "Capacity Calibration");
        Assert.Equal(expectedScore, factor.Score);
        Assert.Equal(expectedStatus, factor.Status);
    }

    [Fact]
    public async Task CalculateSprintCapacityAsync_DeductsBlockerHoursAndCalibratesCapacity()
    {
        using var dbContext = CreateInMemoryDbContext();
        var sprintId = Guid.NewGuid();
        var sprint = new Sprint
        {
            Id = sprintId,
            Name = "Sprint Capacity Impediment Test",
            StartDate = new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2026, 9, 14, 0, 0, 0, DateTimeKind.Utc),
            DailyWorkingHours = 8.0,
            CommittedStoryPoints = 40
        };
        dbContext.Sprints.Add(sprint);

        var memberId = Guid.NewGuid();
        var member = new TeamMember
        {
            Id = memberId,
            Name = "Jane Engineer",
            Role = RoleType.Developer,
            IsActive = true
        };
        dbContext.TeamMembers.Add(member);

        // Blocker with 16 blocked hours (2 full working days lost)
        var blocker = new Blocker
        {
            Id = Guid.NewGuid(),
            SprintId = sprintId,
            RaisedById = memberId,
            Title = "Staging Cluster Down",
            Description = "Kubernetes nodes crashing",
            BlockedHours = 16.0,
            SlaHoursLimit = 8
        };
        dbContext.Blockers.Add(blocker);
        await dbContext.SaveChangesAsync();

        var service = new MetricsCalculatorService(dbContext);

        var capacity = await service.CalculateSprintCapacityAsync(sprintId);

        Assert.NotNull(capacity);
        Assert.Equal(16.0, capacity.TotalBlockerHours);
        Assert.True(capacity.NetAvailableHours < capacity.TotalAvailableHours);
        Assert.Equal(Math.Round(capacity.TotalAvailableHours - 16.0, 1), capacity.NetAvailableHours);

        var memberCap = Assert.Single(capacity.MemberBreakdown);
        Assert.Equal(16.0, memberCap.BlockerHours);
        Assert.Equal(Math.Round(memberCap.AvailableHours - 16.0, 1), memberCap.NetAvailableHours);
    }

    [Fact]
    public async Task CalculateSprintCapacityAsync_BlockerHoursExceedGross_ClampsNetCapacityToZero()
    {
        using var dbContext = CreateInMemoryDbContext();
        var sprintId = Guid.NewGuid();
        var memberId = Guid.NewGuid();

        var member = new TeamMember
        {
            Id = memberId,
            Name = "Dev Single",
            IsActive = true
        };
        dbContext.TeamMembers.Add(member);

        var sprint = new Sprint
        {
            Id = sprintId,
            Name = "Short Sprint",
            StartDate = new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2026, 9, 2, 0, 0, 0, DateTimeKind.Utc), // 2 days * 8h = 16h
            DailyWorkingHours = 8.0,
            IsActive = true
        };
        dbContext.Sprints.Add(sprint);

        // Blocker with 50 hours (exceeding 16h gross)
        var blocker = new Blocker
        {
            Id = Guid.NewGuid(),
            SprintId = sprintId,
            Title = "Major Fire",
            Description = "Total lockdown",
            BlockedHours = 50.0
        };
        dbContext.Blockers.Add(blocker);
        await dbContext.SaveChangesAsync();

        var service = new MetricsCalculatorService(dbContext);
        var capacity = await service.CalculateSprintCapacityAsync(sprintId);

        Assert.NotNull(capacity);
        Assert.Equal(16.0, capacity.TotalAvailableHours);
        Assert.Equal(50.0, capacity.TotalBlockerHours);
        Assert.Equal(0.0, capacity.NetAvailableHours); // Clamped via Math.Max(0, ...)
    }
}
