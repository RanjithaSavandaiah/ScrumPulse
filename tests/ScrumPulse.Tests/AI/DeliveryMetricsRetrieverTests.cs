namespace ScrumPulse.Tests.AI;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.AI.Retrieval;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Persistence;
using Xunit;

public class DeliveryMetricsRetrieverTests
{
    private static readonly DateTime SprintMonday = new(2026, 9, 7, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task LeaveFigures_CountOnlyWorkingDaysInsideTheSprint()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"retriever-tests-{Guid.NewGuid()}")
            .Options;
        await using var dbContext = new AppDbContext(options);

        var memberId = Guid.NewGuid();
        var sprint = new Sprint
        {
            Id = Guid.NewGuid(),
            Name = "Sprint 1",
            StartDate = SprintMonday,
            EndDate = SprintMonday.AddDays(11),
            DailyWorkingHours = 8,
            IsActive = true
        };

        dbContext.TeamMembers.Add(new TeamMember { Id = memberId, Name = "Test Member", Role = RoleType.Developer });
        dbContext.Sprints.Add(sprint);
        dbContext.TeamLeaves.AddRange(
            Leave(memberId, fromDay: -60, toDay: -50),
            Leave(memberId, fromDay: -3, toDay: 1),
            Leave(memberId, fromDay: 3, toDay: 3, LeaveSlotType.FirstHalf),
            Leave(memberId, fromDay: 14, toDay: 18));
        await dbContext.SaveChangesAsync();

        var retriever = new DeliveryMetricsRetriever(dbContext);

        // Monday and Tuesday from the straddling leave, plus the half day.
        Assert.Equal(2.5, (await retriever.BuildSprintContextAsync(sprint.Id)).TotalLeaveDays);
        Assert.Equal((10 - 2.5) * 8, (await retriever.BuildMemberContextAsync(memberId)).NetCapacityHours);
    }

    private static TeamLeave Leave(
        Guid memberId,
        int fromDay,
        int toDay,
        LeaveSlotType slot = LeaveSlotType.FullDay) =>
        new()
        {
            Id = Guid.NewGuid(),
            TeamMemberId = memberId,
            StartDate = SprintMonday.AddDays(fromDay),
            EndDate = SprintMonday.AddDays(toDay),
            LeaveSlot = slot,
            IsApproved = true
        };
}
