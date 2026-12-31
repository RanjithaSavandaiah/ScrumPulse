namespace ScrumPulse.Tests.Controllers;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Api.Controllers;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Persistence;
using Xunit;

public class PullRequestsControllerTests
{
    private static readonly CancellationToken NoCancellation = CancellationToken.None;

    private static AppDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: $"ScrumPulse_PrDb_{Guid.NewGuid()}")
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task Create_And_GetDeveloperMetrics_CalculatesActionabilityCorrectly()
    {
        using var dbContext = CreateInMemoryDb();
        var developer = new TeamMember { Name = "Karin (Developer)", Email = "karin@test.com", Role = RoleType.Developer };
        var reviewer = new TeamMember { Name = "Oscar (Developer)", Email = "oscar@test.com", Role = RoleType.Developer };
        var sprint = new Sprint { Name = "Sprint 25", StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddDays(14) };

        dbContext.TeamMembers.AddRange(developer, reviewer);
        dbContext.Sprints.Add(sprint);
        await dbContext.SaveChangesAsync();

        var controller = new PullRequestsController(dbContext, null!);

        var request1 = new CreatePullRequestLogRequest(
            WorkItemId: null,
            AuthorId: developer.Id,
            ReviewerId: reviewer.Id,
            SprintId: sprint.Id,
            PrNumber: "PR-101",
            PrTitle: "OAuth 2.0 PKCE flow",
            PrUrl: "https://github.com/org/repo/pull/101",
            TotalCommentsCount: 10,
            ActionableCommentsCount: 4,
            ReviewSummary: "Refactored token refresh logic",
            ReviewStatus: "Approved"
        );

        var request2 = new CreatePullRequestLogRequest(
            WorkItemId: null,
            AuthorId: developer.Id,
            ReviewerId: reviewer.Id,
            SprintId: sprint.Id,
            PrNumber: "PR-102",
            PrTitle: "Staging Webhook integration",
            PrUrl: "https://github.com/org/repo/pull/102",
            TotalCommentsCount: 6,
            ActionableCommentsCount: 2,
            ReviewSummary: "Added retry backoff for webhooks",
            ReviewStatus: "Merged"
        );

        await controller.Create(request1, NoCancellation);
        await controller.Create(request2, NoCancellation);

        var result = await controller.GetDeveloperMetrics(sprint.Id, NoCancellation);
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var metrics = Assert.IsAssignableFrom<IEnumerable<DeveloperPrMetricsDto>>(okResult.Value);

        var devMetric = metrics.First(metric => metric.DeveloperId == developer.Id);
        Assert.Equal(2, devMetric.TotalPrsCreated);
        Assert.Equal(16, devMetric.TotalCommentsReceived);
        Assert.Equal(6, devMetric.ActionableCommentsReceived);
        Assert.Equal(37.5, devMetric.ActionabilityRatePercentage); // (6 / 16) * 100
        Assert.Equal(8.0, devMetric.AvgCommentsPerPr); // 16 / 2
        Assert.Equal(2, devMetric.Prs.Count);
    }
}
