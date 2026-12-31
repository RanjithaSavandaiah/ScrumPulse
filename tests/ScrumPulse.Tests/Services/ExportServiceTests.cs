namespace ScrumPulse.Tests.Services;

using System.Text;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Services;
using Xunit;

public class ExportServiceTests
{
    private static AppDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task ExportSprintCsvAsync_WhenSprintNotFound_ReturnsNull()
    {
        using var dbContext = CreateInMemoryDbContext();
        var service = new ExportService(dbContext);

        var result = await service.ExportSprintCsvAsync(Guid.NewGuid());
        Assert.Null(result);
    }

    [Fact]
    public async Task ExportSprintCsvAsync_WhenSprintExists_ReturnsValidCsvFile()
    {
        using var dbContext = CreateInMemoryDbContext();
        var member = new TeamMember { Name = "Dev One", Role = RoleType.Developer };
        var sprint = new Sprint { Name = "Sprint 10", StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddDays(14) };
        var workItem = new WorkItem
        {
            Key = "SP-101",
            Title = "Implement Export Service",
            Assignee = member,
            Sprint = sprint,
            Type = WorkItemType.UserStory,
            Status = WorkItemStatus.Done,
            Priority = PriorityLevel.High,
            StoryPoints = 5,
            CompletedAtUtc = DateTime.UtcNow
        };
        dbContext.WorkItems.Add(workItem);
        await dbContext.SaveChangesAsync();

        var service = new ExportService(dbContext);
        var result = await service.ExportSprintCsvAsync(sprint.Id);

        Assert.NotNull(result);
        Assert.Equal("text/csv", result.ContentType);
        Assert.StartsWith("Sprint_10_Report_", result.FileName);
        Assert.EndsWith(".csv", result.FileName);

        var csvText = Encoding.UTF8.GetString(result.Content);
        Assert.Contains("Key,Title,Type,Status", csvText);
        Assert.Contains("SP-101", csvText);
        Assert.Contains("Implement Export Service", csvText);
        Assert.Contains("Dev One", csvText);
    }

    [Fact]
    public async Task ExportJsonAsync_ReturnsSerializedBundle()
    {
        using var dbContext = CreateInMemoryDbContext();
        var member = new TeamMember { Name = "Lead Dev", Role = RoleType.ScrumMaster };
        var sprint = new Sprint { Name = "Sprint Global", StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddDays(14) };
        dbContext.TeamMembers.Add(member);
        dbContext.Sprints.Add(sprint);
        await dbContext.SaveChangesAsync();

        var service = new ExportService(dbContext);
        var result = await service.ExportJsonAsync();

        Assert.NotNull(result);
        Assert.Equal("application/json", result.ContentType);
        Assert.StartsWith("ScrumPulse_Export_", result.FileName);

        var json = Encoding.UTF8.GetString(result.Content);
        Assert.Contains("ScrumPulse", json);
        Assert.Contains("Sprint Global", json);
        Assert.Contains("Lead Dev", json);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExportJsonAsync_IncludesOneToOneFeedbackOnlyWhenAsked(bool include)
    {
        using var dbContext = CreateInMemoryDbContext();
        dbContext.Monthly1on1Feedbacks.Add(new Monthly1on1Feedback { TeamMemberId = Guid.NewGuid(), ActionItems = "Private note" });
        await dbContext.SaveChangesAsync();

        var result = await new ExportService(dbContext).ExportJsonAsync(includeOneToOneFeedback: include);

        Assert.Equal(include, Encoding.UTF8.GetString(result.Content).Contains("Private note", StringComparison.Ordinal));
    }
}
