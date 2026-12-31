namespace ScrumPulse.Tests.Api;

using System.Net;
using System.Net.Http.Json;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using Xunit;

/// <summary>Guarantees that only hold if the whole request pipeline is wired together correctly.</summary>
public class SquadPrivacyApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Leave_IsNotVisibleToAnotherSquad()
    {
        var squad = await factory.CreateSquadAsync();
        var other = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        await squad.SaveAsync(new TeamLeave { TeamMemberId = anna.Id, StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow, Reason = "Hospital appointment", LeaveType = LeaveCategory.SickLeave });

        Assert.Single(await squad.Member.GetAsync<List<TeamLeaveDto>>("/api/leaves"));
        Assert.Empty(await other.Member.GetAsync<List<TeamLeaveDto>>("/api/leaves"));
        Assert.Empty(await other.Lead.GetAsync<List<TeamLeaveDto>>($"/api/leaves?memberId={anna.Id}"));

        var sprint = await squad.AddSprintAsync();
        Assert.Equal(anna.Id, Assert.Single((await squad.Member.GetAsync<SprintCapacityDto>($"/api/leaves/capacity/{sprint.Id}")).MemberBreakdown, member => member.LeaveDays > 0 || member.MemberId == anna.Id).MemberId);
        Assert.DoesNotContain((await other.Lead.GetAsync<SprintCapacityDto>($"/api/leaves/capacity/{sprint.Id}")).MemberBreakdown, member => member.MemberId == anna.Id);
    }

    [Fact]
    public async Task AnonymousRetroCard_DoesNotIdentifyItsAuthor()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();

        var created = await squad.Member.PostAsJsonAsync(
            "/api/retrospectives/cards",
            new CreateRetroCardRequest(null, RetroCategory.DidntGoWell, "Too many meetings", anna.Id, IsAnonymous: true),
            ApiFactory.Json);

        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.DoesNotContain(anna.Id.ToString(), await created.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(anna.Id.ToString(), await squad.Member.GetStringAsync("/api/retrospectives/cards"), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CachedList_IsNotReusedForADifferentFilter()
    {
        var squad = await factory.CreateSquadAsync();
        var first = await squad.AddSprintAsync("First");
        var second = await squad.AddSprintAsync("Second", active: false);
        await squad.SaveAsync(
            new WorkItem { Title = "In first", SprintId = first.Id },
            new WorkItem { Title = "In second", SprintId = second.Id });

        var fromFirst = await squad.Member.GetAsync<List<WorkItemDto>>($"/api/workitems?sprintId={first.Id}");
        var fromSecond = await squad.Member.GetAsync<List<WorkItemDto>>($"/api/workitems?sprintId={second.Id}");

        Assert.Equal("In first", Assert.Single(fromFirst).Title);
        Assert.Equal("In second", Assert.Single(fromSecond).Title);
    }

    [Fact]
    public async Task SavedChange_IsVisibleOnTheNextRead()
    {
        var squad = await factory.CreateSquadAsync();
        Assert.Empty(await squad.Member.GetAsync<List<WorkItemDto>>("/api/workitems"));
        Assert.Empty(await squad.Lead.GetAsync<List<WorkItemDto>>("/api/workitems"));

        await squad.Member.PostAsJsonAsync("/api/workitems", new CreateWorkItemRequest("New bug", Type: WorkItemType.Bug), ApiFactory.Json);

        Assert.Single(await squad.Member.GetAsync<List<WorkItemDto>>("/api/workitems"));
        Assert.Single(await squad.Lead.GetAsync<List<WorkItemDto>>("/api/workitems"));
    }
}
