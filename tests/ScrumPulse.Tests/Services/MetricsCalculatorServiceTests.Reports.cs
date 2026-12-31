namespace ScrumPulse.Tests.Services;

using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Services;
using Xunit;

public partial class MetricsCalculatorServiceTests
{
    [Fact]
    public async Task GenerateExecutiveReportAsync_CalculatesSayDoRatioAndStageLatencies()
    {
        using var dbContext = CreateInMemoryDbContext();
        var sprintId = Guid.NewGuid();
        var sprint = new Sprint
        {
            Id = sprintId,
            Name = "Sprint 24",
            Goal = "Deliver core features",
            CommittedStoryPoints = 20
        };
        dbContext.Sprints.Add(sprint);

        var baseTime = new DateTime(2026, 8, 3, 9, 0, 0, DateTimeKind.Utc); // Monday 9:00 AM

        // 2 completed items = 16 points (80% Say-Do)
        // Item 1: Pickup 2.0h, Dev 10.0h, Review 4.0h, Merge 1.0h, QA 3.0h
        var item1 = new WorkItem
        {
            Id = Guid.NewGuid(),
            SprintId = sprintId,
            Key = "SP-101",
            Title = "Feature Alpha",
            Status = WorkItemStatus.Done,
            StoryPoints = 8,
            CreatedAtUtc = baseTime,                                          // Monday 09:00
            PickedUpAtUtc = new DateTime(2026, 8, 3, 11, 0, 0, DateTimeKind.Utc), // Monday 11:00 (2.0h)
            PrCreatedAtUtc = new DateTime(2026, 8, 4, 12, 30, 0, DateTimeKind.Utc), // Mon 11:00-17:30 (6.5h) + Tue 09:00-12:30 (3.5h) = 10.0h
            PrApprovedAtUtc = new DateTime(2026, 8, 4, 16, 30, 0, DateTimeKind.Utc), // Tue 12:30-16:30 = 4.0h
            PrMergedAtUtc = new DateTime(2026, 8, 4, 17, 30, 0, DateTimeKind.Utc), // Tue 16:30-17:30 = 1.0h
            QaStartedAtUtc = new DateTime(2026, 8, 4, 17, 30, 0, DateTimeKind.Utc),
            CompletedAtUtc = new DateTime(2026, 8, 5, 12, 0, 0, DateTimeKind.Utc)  // Wed 09:00-12:00 = 3.0h (overnight Tue 17:30-Wed 09:00 excluded)
        };
        // Item 2: Pickup 3.0h, Dev 12.0h, Review 5.0h, Merge 1.0h, QA 4.0h
        var item2 = new WorkItem
        {
            Id = Guid.NewGuid(),
            SprintId = sprintId,
            Key = "SP-102",
            Title = "Feature Beta",
            Status = WorkItemStatus.Done,
            StoryPoints = 8,
            CreatedAtUtc = baseTime,                                          // Monday 09:00
            PickedUpAtUtc = new DateTime(2026, 8, 3, 12, 0, 0, DateTimeKind.Utc), // Monday 12:00 (3.0h)
            PrCreatedAtUtc = new DateTime(2026, 8, 4, 15, 30, 0, DateTimeKind.Utc), // Mon 12:00-17:30 (5.5h) + Tue 09:00-15:30 (6.5h) = 12.0h
            PrApprovedAtUtc = new DateTime(2026, 8, 5, 12, 0, 0, DateTimeKind.Utc), // Tue 15:30-17:30 (2.0h) + Wed 09:00-12:00 (3.0h) = 5.0h
            PrMergedAtUtc = new DateTime(2026, 8, 5, 13, 0, 0, DateTimeKind.Utc), // Wed 12:00-13:00 = 1.0h
            QaStartedAtUtc = new DateTime(2026, 8, 5, 13, 0, 0, DateTimeKind.Utc),
            CompletedAtUtc = new DateTime(2026, 8, 5, 17, 0, 0, DateTimeKind.Utc)  // Wed 13:00-17:00 = 4.0h
        };
        // 1 in-flight item = 4 points
        var item3 = new WorkItem
        {
            Id = Guid.NewGuid(),
            SprintId = sprintId,
            Key = "SP-103",
            Title = "Feature Gamma",
            Status = WorkItemStatus.InProgress,
            StoryPoints = 4
        };

        dbContext.WorkItems.AddRange(item1, item2, item3);

        // 1 active blocker
        var blocker = new Blocker
        {
            Id = Guid.NewGuid(),
            SprintId = sprintId,
            Title = "API Key missing",
            RaisedAtUtc = baseTime.AddHours(-6.0),
            ResolvedAtUtc = null
        };
        dbContext.Blockers.Add(blocker);
        await dbContext.SaveChangesAsync();

        var service = new MetricsCalculatorService(dbContext);

        var report = await service.GenerateExecutiveReportAsync(sprintId);

        Assert.NotNull(report);
        Assert.Equal(20, report.CommittedPoints);
        Assert.Equal(16, report.DeliveredPoints);
        Assert.Equal(4, report.InFlightPoints);
        Assert.Equal(80, report.SayDoRatioPercentage); // (16/20)*100 = 80%
        Assert.Equal(1, report.ActiveBlockersCount);
        Assert.Equal(2.5, report.AvgPickupLatencyHours); // (2.0 + 3.0) / 2 = 2.5
        Assert.Equal(11.0, report.AvgDevTimeHours); // (10.0 + 12.0) / 2 = 11.0
        Assert.Equal(4.5, report.AvgPrReviewHours); // (4.0 + 5.0) / 2 = 4.5
        Assert.Equal(1.0, report.AvgPrMergeHours); // (1.0 + 1.0) / 2 = 1.0
        Assert.Equal(3.5, report.AvgQaTestingHours); // (3.0 + 4.0) / 2 = 3.5
        Assert.Equal(22.5, report.AvgTotalCycleTimeHours); // 2.5 + 11.0 + 4.5 + 1.0 + 3.5 = 22.5
        Assert.Contains("# Sprint 24", report.ExecutiveSummaryMarkdown);
    }

    [Fact]
    public async Task GetVelocityTrendAsync_CalculatesChronologicalTrendAndRollingAverage()
    {
        using var dbContext = CreateInMemoryDbContext();
        var s1Id = Guid.NewGuid();
        var s2Id = Guid.NewGuid();
        var firstSprint = new Sprint { Id = s1Id, Name = "Sprint 1", StartDate = new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc), EndDate = new DateTime(2026, 7, 14, 0, 0, 0, DateTimeKind.Utc), CommittedStoryPoints = 20 };
        var secondSprint = new Sprint { Id = s2Id, Name = "Sprint 2", StartDate = new DateTime(2026, 7, 15, 0, 0, 0, DateTimeKind.Utc), EndDate = new DateTime(2026, 7, 28, 0, 0, 0, DateTimeKind.Utc), CommittedStoryPoints = 30 };
        dbContext.Sprints.AddRange(firstSprint, secondSprint);

        var item1 = new WorkItem { Id = Guid.NewGuid(), SprintId = s1Id, Status = WorkItemStatus.Done, StoryPoints = 18, Title = "PBI 1" };
        var item2 = new WorkItem { Id = Guid.NewGuid(), SprintId = s2Id, Status = WorkItemStatus.Done, StoryPoints = 27, Title = "PBI 2" };
        dbContext.WorkItems.AddRange(item1, item2);
        await dbContext.SaveChangesAsync();

        var service = new MetricsCalculatorService(dbContext);

        var trend = await service.GetVelocityTrendAsync(6);

        Assert.NotNull(trend);
        Assert.Equal(2, trend.Sprints.Count);
        Assert.Equal(18, trend.Sprints[0].DeliveredPoints);
        Assert.Equal(27, trend.Sprints[1].DeliveredPoints);
        Assert.Equal(18.0, trend.Sprints[0].RollingAverageVelocity);
        Assert.Equal(22.5, trend.Sprints[1].RollingAverageVelocity); // (18 + 27) / 2 = 22.5
        Assert.Equal(22.5, trend.AverageVelocity);
    }

    [Fact]
    public async Task CompareSprintsAsync_CalculatesDeltasAndSummary()
    {
        using var dbContext = CreateInMemoryDbContext();
        var sprint1 = new Sprint
        {
            Id = Guid.NewGuid(),
            Name = "Sprint 10",
            CommittedStoryPoints = 30,
            StartDate = DateTime.UtcNow.AddDays(-28),
            EndDate = DateTime.UtcNow.AddDays(-14)
        };
        var sprint2 = new Sprint
        {
            Id = Guid.NewGuid(),
            Name = "Sprint 11",
            CommittedStoryPoints = 35,
            StartDate = DateTime.UtcNow.AddDays(-14),
            EndDate = DateTime.UtcNow
        };
        dbContext.Sprints.AddRange(sprint1, sprint2);

        // Sprint 1: delivered 20 pts (1 story), 2 blockers
        dbContext.WorkItems.Add(new WorkItem
        {
            Id = Guid.NewGuid(),
            SprintId = sprint1.Id,
            Status = WorkItemStatus.Done,
            StoryPoints = 20,
            Title = "Sprint 1 Story"
        });
        dbContext.Blockers.AddRange(
            new Blocker { Id = Guid.NewGuid(), SprintId = sprint1.Id, Title = "B1" },
            new Blocker { Id = Guid.NewGuid(), SprintId = sprint1.Id, Title = "B2" }
        );

        // Sprint 2: delivered 32 pts (1 story), 0 blockers
        dbContext.WorkItems.Add(new WorkItem
        {
            Id = Guid.NewGuid(),
            SprintId = sprint2.Id,
            Status = WorkItemStatus.Done,
            StoryPoints = 32,
            Title = "Sprint 2 Story"
        });

        await dbContext.SaveChangesAsync();

        var service = new MetricsCalculatorService(dbContext);

        var comparison = await service.CompareSprintsAsync(sprint1.Id, sprint2.Id);

        Assert.NotNull(comparison);
        Assert.Equal(sprint1.Id, comparison.SprintAId);
        Assert.Equal(sprint2.Id, comparison.SprintBId);
        Assert.Equal("Sprint 10", comparison.SprintAName);
        Assert.Equal("Sprint 11", comparison.SprintBName);

        var velocityMetric = comparison.Metrics.First(metric => metric.MetricName == "Delivered Story Points");
        Assert.Equal(20, velocityMetric.ValueSprintA);
        Assert.Equal(32, velocityMetric.ValueSprintB);
        Assert.Equal(12, velocityMetric.Delta);
        Assert.True(velocityMetric.IsImprovement);

        var blockerMetric = comparison.Metrics.First(metric => metric.MetricName == "Total Blockers Encountered");
        Assert.Equal(2, blockerMetric.ValueSprintA);
        Assert.Equal(0, blockerMetric.ValueSprintB);
        Assert.Equal(-2, blockerMetric.Delta);
        Assert.True(blockerMetric.IsImprovement);
    }

    [Fact]
    public async Task GenerateExecutiveReportAsync_CalculatesBlockerCapacityDragAndImpactStatement()
    {
        using var dbContext = CreateInMemoryDbContext();
        var sprintId = Guid.NewGuid();
        var sprint = new Sprint
        {
            Id = sprintId,
            Name = "Sprint Executive Blocker Test",
            Goal = "Velocity stability",
            CommittedStoryPoints = 30
        };
        dbContext.Sprints.Add(sprint);

        var blocker1 = new Blocker
        {
            Id = Guid.NewGuid(),
            SprintId = sprintId,
            Title = "API Spec Delay",
            Description = "Waiting on 3rd party",
            BlockedHours = 12.0
        };
        var blocker2 = new Blocker
        {
            Id = Guid.NewGuid(),
            SprintId = sprintId,
            Title = "Database Migration Lock",
            Description = "Deadlock on staging",
            BlockedHours = 4.0
        };
        dbContext.Blockers.AddRange(blocker1, blocker2);
        await dbContext.SaveChangesAsync();

        var service = new MetricsCalculatorService(dbContext);

        var report = await service.GenerateExecutiveReportAsync(sprintId);

        Assert.NotNull(report);
        Assert.Equal(16.0, report.TotalBlockedHours);
        Assert.Equal(2, report.LostStoryPointsCapacity); // 16h / 8h per story point = 2 pts
        Assert.Contains("Blockers cost 16 hours", report.BlockerCapacityImpactSummary);
        Assert.Contains("Blockers cost 16 hours", report.ExecutiveSummaryMarkdown);
    }

    [Fact]
    public async Task GenerateExecutiveReportAsync_ZeroBlockers_HasZeroDragAndNoSlowdownNarrative()
    {
        using var dbContext = CreateInMemoryDbContext();
        var sprintId = Guid.NewGuid();
        var sprint = new Sprint
        {
            Id = sprintId,
            Name = "Sprint Zero Blocker Test",
            CommittedStoryPoints = 20
        };
        dbContext.Sprints.Add(sprint);
        await dbContext.SaveChangesAsync();

        var service = new MetricsCalculatorService(dbContext);
        var report = await service.GenerateExecutiveReportAsync(sprintId);

        Assert.NotNull(report);
        Assert.Equal(0, report.TotalBlockedHours);
        Assert.Equal(0, report.LostStoryPointsCapacity);
        Assert.Contains("No hours were lost", report.BlockerCapacityImpactSummary);
    }
}
