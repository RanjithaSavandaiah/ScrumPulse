namespace ScrumPulse.Tests.AI;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.AI.Services;
using ScrumPulse.AI.Strategies;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Services;
using Xunit;

public class MicrosoftAgentServiceTests
{
    private (AppDbContext db, MicrosoftAgentService aiService) CreateTestService()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: $"ScrumPulse_AiTestDb_{Guid.NewGuid()}")
            .Options;

        var dbContext = new AppDbContext(options);
        var store = new MemoryIdempotencyStore();
        var aiService = AiTestHarness.CreateService(dbContext, store);
        return (dbContext, aiService);
    }

    [Fact]
    public async Task AnalyzeIndividualPerformanceAsync_ReturnsSynthesizedRecommendations()
    {
        var (dbContext, aiService) = CreateTestService();
        using (dbContext)
        {
            var memberId = Guid.NewGuid();
            var result = await aiService.GenerateIndividualCoachingAsync(memberId);

            Assert.NotNull(result);
            Assert.Equal("this engineer", result.Title);
            Assert.NotEmpty(result.Summary);
            Assert.NotEmpty(result.KeyFindings);
            Assert.NotEmpty(result.ActionableRecommendations);
            Assert.NotEmpty(result.RiskLevel);
        }
    }

    [Fact]
    public async Task AnalyzeProjectRisksAsync_ReturnsRiskRadarInsights()
    {
        var (dbContext, aiService) = CreateTestService();
        using (dbContext)
        {
            var sprintId = Guid.NewGuid();
            var result = await aiService.GenerateProjectSprintInsightsAsync(sprintId);

            Assert.NotNull(result);
            Assert.Equal("the current sprint", result.Title);
            Assert.NotEmpty(result.Summary);
            Assert.NotEmpty(result.KeyFindings);
            Assert.NotEmpty(result.ActionableRecommendations);
        }
    }

    [Fact]
    public async Task AnalyzeCompanyStrategicCollaborationAsync_WhenEmpty_ReturnsNoDataToAnalyze()
    {
        var (dbContext, aiService) = CreateTestService();
        using (dbContext)
        {
            var result = await aiService.GenerateCompanyStrategicInsightsAsync();

            Assert.NotNull(result);
            Assert.Equal("All sprints", result.Title);
            Assert.Equal(IInsightGenerator.NoData, result.RiskLevel);
            Assert.NotEmpty(result.ActionableRecommendations);
        }
    }

    [Fact]
    public async Task AnalyzeCompanyStrategicCollaborationAsync_WithData_ComputesFactualMetrics()
    {
        var (dbContext, aiService) = CreateTestService();
        using (dbContext)
        {
            var sprint = new ScrumPulse.Domain.Entities.Sprint
            {
                Id = Guid.NewGuid(),
                Name = "Sprint 1",
                StartDate = DateTime.UtcNow.AddDays(-14),
                EndDate = DateTime.UtcNow.AddDays(-1),
                IsActive = false
            };
            dbContext.Sprints.Add(sprint);

            var item = new ScrumPulse.Domain.Entities.WorkItem
            {
                Id = Guid.NewGuid(),
                SprintId = sprint.Id,
                Title = "Feature A",
                StoryPoints = 8,
                Status = ScrumPulse.Domain.Enums.WorkItemStatus.Done
            };
            dbContext.WorkItems.Add(item);
            await dbContext.SaveChangesAsync();

            var result = await aiService.GenerateCompanyStrategicInsightsAsync();

            Assert.NotNull(result);
            Assert.NotEqual(IInsightGenerator.NoData, result.RiskLevel);
            Assert.Contains(result.KeyFindings, finding => finding.Contains("8 story points"));
            Assert.DoesNotContain(result.KeyFindings, finding => finding.Contains("18% over the past 3 sprints"));
        }
    }

    [Theory]
    [InlineData("Developer", "How do I improve PR turnaround?")]
    [InlineData("ScrumMaster", "How can we unblock client dependencies?")]
    [InlineData("QaEngineer", "What are the escaped defects in staging?")]
    [InlineData("Cdl", "How to conduct monthly 1:1 reviews?")]
    [InlineData("ClientStakeholder", "What is our offshore delivery predictability?")]
    public async Task AskAgileCopilotAsync_ProvidesTailoredContextualAnswersForDifferentRoles(string role, string prompt)
    {
        var (dbContext, aiService) = CreateTestService();
        using (dbContext)
        {
            var response = await aiService.ProcessCopilotChatAsync(new CopilotChatRequest(prompt, role));

            Assert.NotNull(response);
            Assert.NotEmpty(response.Answer);
            Assert.NotEmpty(response.SuggestedFollowUps);
        }
    }
}
