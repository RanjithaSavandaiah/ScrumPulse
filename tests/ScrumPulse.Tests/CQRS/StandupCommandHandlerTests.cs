namespace ScrumPulse.Tests.CQRS;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Domain.Common;
using ScrumPulse.Application.CQRS.Standups;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Persistence;
using Xunit;

public class StandupCommandHandlerTests
{
    private static AppDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task GetStandupsQueryHandler_FiltersBySprintAndMember()
    {
        using var dbContext = CreateInMemoryDbContext();
        var sprint1 = new Sprint { Name = "Sprint 1", StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddDays(14) };
        var sprint2 = new Sprint { Name = "Sprint 2", StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddDays(14) };
        dbContext.Sprints.AddRange(sprint1, sprint2);

        var member1 = new TeamMember { Name = "Eve", Role = RoleType.Developer };
        var member2 = new TeamMember { Name = "Frank", Role = RoleType.Developer };
        dbContext.TeamMembers.AddRange(member1, member2);

        dbContext.DailyStandups.AddRange(
            new DailyStandup { SprintId = sprint1.Id, TeamMember = member1, YesterdaySummary = "Y1", TodayPlan = "T1", StandupDate = DateTime.UtcNow },
            new DailyStandup { SprintId = sprint2.Id, TeamMember = member2, YesterdaySummary = "Y2", TodayPlan = "T2", StandupDate = DateTime.UtcNow }
        );
        await dbContext.SaveChangesAsync();

        var handler = new GetStandupsQueryHandler(dbContext);
        var result = (await handler.HandleAsync(new GetStandupsQuery(SprintId: sprint1.Id))).ToList();

        Assert.Single(result);
        Assert.Equal("Eve", result[0].TeamMemberName);
    }

    [Fact]
    public async Task SubmitStandupCommandHandler_Success_CreatesStandup()
    {
        using var dbContext = CreateInMemoryDbContext();
        var member = new TeamMember { Name = "Grace", Role = RoleType.Developer };
        dbContext.TeamMembers.Add(member);
        await dbContext.SaveChangesAsync();

        var handler = new SubmitStandupCommandHandler(dbContext);
        var request = new SubmitStandupRequest(
            member.Id,
            "Finished API endpoint",
            "Writing unit tests",
            "None",
            9,
            null
        );

        var result = await handler.HandleAsync(new SubmitStandupCommand(request));

        var standupDto = Assert.IsType<DailyStandupDto>(result.Value);
        Assert.Equal("Grace", standupDto.TeamMemberName);
        Assert.Equal("Finished API endpoint", standupDto.YesterdaySummary);
    }

    [Fact]
    public async Task SubmitStandupCommandHandler_MissingFields_ReturnsBadRequest()
    {
        using var dbContext = CreateInMemoryDbContext();
        var handler = new SubmitStandupCommandHandler(dbContext);

        var res1 = await handler.HandleAsync(new SubmitStandupCommand(new SubmitStandupRequest(Guid.Empty, "Y", "T", null, 5, null)));
        Assert.IsType<Invalid>(res1.Value);

        var res2 = await handler.HandleAsync(new SubmitStandupCommand(new SubmitStandupRequest(Guid.NewGuid(), "", "T", null, 5, null)));
        Assert.IsType<Invalid>(res2.Value);

        var res3 = await handler.HandleAsync(new SubmitStandupCommand(new SubmitStandupRequest(Guid.NewGuid(), "Y", " ", null, 5, null)));
        Assert.IsType<Invalid>(res3.Value);
    }

    [Fact]
    public async Task UpdateStandupCommandHandler_Success_UpdatesFields()
    {
        using var dbContext = CreateInMemoryDbContext();
        var member = new TeamMember { Name = "Heidi", Role = RoleType.Developer };
        var standup = new DailyStandup { TeamMember = member, YesterdaySummary = "Old Y", TodayPlan = "Old T", StandupDate = DateTime.UtcNow };
        dbContext.DailyStandups.Add(standup);
        await dbContext.SaveChangesAsync();

        var handler = new UpdateStandupCommandHandler(dbContext);
        var updateRequest = new SubmitStandupRequest(member.Id, "New Y", "New T", "Blocked on PR", 7, null);

        var result = await handler.HandleAsync(new UpdateStandupCommand(standup.Id, updateRequest));

        var standupDto = Assert.IsType<DailyStandupDto>(result.Value);
        Assert.Equal("New Y", standupDto.YesterdaySummary);
        Assert.Equal("Blocked on PR", standupDto.BlockersText);
    }

    [Fact]
    public async Task DeleteStandupCommandHandler_Success_DeletesEntity()
    {
        using var dbContext = CreateInMemoryDbContext();
        var standup = new DailyStandup { YesterdaySummary = "Y", TodayPlan = "T", StandupDate = DateTime.UtcNow };
        dbContext.DailyStandups.Add(standup);
        await dbContext.SaveChangesAsync();

        var handler = new DeleteStandupCommandHandler(dbContext);
        var success = await handler.HandleAsync(new DeleteStandupCommand(standup.Id));

        Assert.True(success);
        Assert.Empty(await dbContext.DailyStandups.ToListAsync());
    }
}
