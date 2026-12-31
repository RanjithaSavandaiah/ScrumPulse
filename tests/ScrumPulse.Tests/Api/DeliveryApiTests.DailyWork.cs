namespace ScrumPulse.Tests.Api;

using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;
using Xunit;

public partial class DeliveryApiTests
{
    // Standups

    [Fact]
    public async Task Standup_CanBeSubmittedFilteredCorrectedAndDeleted()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var bob = await squad.AddMemberAsync("Bob");
        var sprint = await squad.AddSprintAsync();

        var saved = await (await Post(squad.Member, "/api/standups", new SubmitStandupRequest(anna.Id, "Login", "Tests", null, 4, sprint.Id))).ReadAsync<DailyStandupDto>();
        await Post(squad.Member, "/api/standups", new SubmitStandupRequest(bob.Id, "Review", "Deploy", "Waiting for access", 3, null));
        Assert.Equal(("Anna", "None"), (saved.TeamMemberName, saved.BlockersText));

        async Task<string[]> Names(string query) =>
            [.. (await squad.Member.GetAsync<List<DailyStandupDto>>($"/api/standups?{query}")).Select(standup => standup.TeamMemberName).Order()];
        Assert.Equal(["Anna"], await Names($"sprintId={sprint.Id}"));
        Assert.Equal(["Bob"], await Names($"memberId={bob.Id}"));
        Assert.Equal(["Anna", "Bob"], await Names($"date={DateTime.UtcNow:yyyy-MM-dd}"));
        Assert.Empty(await Names("date=2020-01-01"));

        var url = $"/api/standups/{saved.Id}";
        var corrected = await (await Put(squad.Member, url, new SubmitStandupRequest(anna.Id, "Login page", "Tests", null, 5, null))).ReadAsync<DailyStandupDto>();
        Assert.Equal(("Login page", 5, (Guid?)sprint.Id), (corrected.YesterdaySummary, corrected.MoodScore, corrected.SprintId));
        var moved = await (await Put(squad.Member, url, new SubmitStandupRequest(bob.Id, "Login page", "Tests", "Blocked", 5, sprint.Id))).ReadAsync<DailyStandupDto>();
        Assert.Equal(("Bob", "Blocked"), (moved.TeamMemberName, moved.BlockersText));

        Assert.Equal(HttpStatusCode.NoContent, (await squad.Lead.DeleteAsync(url)).StatusCode);
    }

    [Theory]
    [InlineData(false, "Did things", "Do things")]
    [InlineData(true, "     ", "Do things")]
    [InlineData(true, "Did things", "     ")]
    public async Task IncompleteStandup_IsRejected(bool hasMember, string yesterday, string today)
    {
        var squad = await factory.CreateSquadAsync();
        var request = new SubmitStandupRequest(hasMember ? Guid.NewGuid() : Guid.Empty, yesterday, today, null, 4, null);

        Assert.Equal(HttpStatusCode.BadRequest, (await Post(squad.Member, "/api/standups", request)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Put(squad.Member, $"/api/standups/{Guid.NewGuid()}", request)).StatusCode);
    }

    [Fact]
    public async Task ClearingStandups_NeedsThePinAndOnlyAffectsOneSquad()
    {
        var squad = await factory.CreateSquadAsync();
        var other = await factory.CreateSquadAsync();
        foreach (var each in new[] { squad, other })
        {
            var member = await each.AddMemberAsync();
            await each.SaveAsync(new DailyStandup { TeamMemberId = member.Id, YesterdaySummary = "a", TodayPlan = "b" });
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await squad.Lead.DeleteAsync("/api/standups/clear-all")).StatusCode);

        squad.Lead.DefaultRequestHeaders.Add("X-Admin-Key", ApiFactory.Pin);
        Assert.Equal(HttpStatusCode.NoContent, (await squad.Lead.DeleteAsync("/api/standups/clear-all")).StatusCode);

        Assert.Empty(await squad.Member.GetAsync<List<DailyStandupDto>>("/api/standups"));
        Assert.Single(await other.Member.GetAsync<List<DailyStandupDto>>("/api/standups"));
    }

    // Blockers

    [Fact]
    public async Task Blocker_CanBeRaisedUpdatedResolvedAndDeleted()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var bob = await squad.AddMemberAsync("Bob");
        var sprint = await squad.AddSprintAsync();
        var item = new WorkItem { Title = "Blocked item" };
        await squad.SaveAsync(item);
        var key = Guid.NewGuid().ToString();

        async Task<BlockerDto> Raise()
        {
            var body = new CreateBlockerRequest("No access", "Waiting for VPN", AnyCategory, 24, RaisedById: anna.Id);
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/blockers") { Content = JsonContent.Create(body, options: ApiFactory.Json) };
            request.Headers.Add("X-Idempotency-Key", key);
            return await (await squad.Member.SendAsync(request)).ReadAsync<BlockerDto>();
        }

        var raised = await Raise();
        Assert.Equal(raised.Id, (await Raise()).Id);
        var url = $"/api/blockers/{raised.Id}";

        var updated = await (await Put(squad.Member, url,
            new CreateBlockerRequest("Still no access", "Escalated", AnyCategory, 8, item.Id, bob.Id, sprint.Id, 3.26))).ReadAsync<BlockerDto>();
        Assert.Equal(
            ("Still no access", 8, (Guid?)item.Id, (Guid?)bob.Id, (Guid?)sprint.Id, 3.3),
            (updated.Title, updated.SlaHoursLimit, updated.WorkItemId, updated.RaisedById, updated.SprintId, updated.BlockedHours));

        Assert.Equal(HttpStatusCode.BadRequest, (await Post(squad.Member, $"{url}/resolve", new ResolveBlockerRequest("     "))).StatusCode);
        var resolved = await (await Post(squad.Member, $"{url}/resolve", new ResolveBlockerRequest("Access granted", 5.5))).ReadAsync<BlockerDto>();
        Assert.True(resolved.IsResolved);
        Assert.Equal(5.5, resolved.BlockedHours);

        Assert.Equal(HttpStatusCode.NoContent, (await squad.Lead.DeleteAsync(url)).StatusCode);
        Assert.Empty(await squad.Member.GetAsync<List<BlockerDto>>($"/api/blockers?sprintId={sprint.Id}"));
    }

    [Fact]
    public async Task ResolvingWithoutHours_UsesTheTimeSpentWaiting()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var waiting = new Blocker { Title = "Old", Description = "x", RaisedById = anna.Id, SlaHoursLimit = 1, RaisedAtUtc = DateTime.UtcNow.AddDays(-7) };
        await squad.SaveAsync(waiting);

        var resolved = await (await Post(squad.Member, $"/api/blockers/{waiting.Id}/resolve", new ResolveBlockerRequest("Done now"))).ReadAsync<BlockerDto>();

        Assert.True(resolved.BlockedHours > 0);
        Assert.True(resolved.IsSlaBreached);
    }

    [Theory]
    [InlineData("     ", "Context")]
    [InlineData("Title", "     ")]
    public async Task IncompleteBlocker_IsRejected(string title, string description)
    {
        var squad = await factory.CreateSquadAsync();

        var response = await Post(squad.Member, "/api/blockers", new CreateBlockerRequest(title, description, AnyCategory, 24));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Blocker_CanBeRaisedWithoutNamingAnyone()
    {
        var squad = await factory.CreateSquadAsync();

        var response = await Post(squad.Member, "/api/blockers", new CreateBlockerRequest("Build is down", "Nobody can merge", AnyCategory, 4));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // Leave

    [Fact]
    public async Task Leave_CanBeRequestedFilteredChangedAndDeleted()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var may = new DateTime(2025, 5, 12, 0, 0, 0, DateTimeKind.Utc);

        var leave = await (await Post(squad.Member, "/api/leaves",
            new SubmitLeaveRequest(anna.Id, may, may.AddDays(1), " Dentist ", "Sick Leave", "Onsite"))).ReadAsync<TeamLeaveDto>();
        Assert.Equal(("Anna", "Dentist", "Onsite", "Developer user"), (leave.TeamMemberName, leave.Reason, leave.Location, leave.CreatedBy));

        async Task<int> Count(string query) => (await squad.Member.GetAsync<List<TeamLeaveDto>>($"/api/leaves?{query}")).Count;
        Assert.Equal(1, await Count("year=2025&month=5"));
        Assert.Equal(0, await Count("year=2025&month=6"));
        Assert.Equal(1, await Count("year=2025"));
        Assert.Equal(0, await Count("year=2024"));
        Assert.Equal(1, await Count("startDate=2025-05-13&endDate=2025-05-20"));
        Assert.Equal(0, await Count("startDate=2025-05-14&endDate=2025-05-20"));

        var changed = await (await Put(squad.Lead, $"/api/leaves/{leave.Id}",
            new SubmitLeaveRequest(anna.Id, may, may.AddDays(-3), " ", "Comp Off", " ", "nonsense"))).ReadAsync<TeamLeaveDto>();
        Assert.Equal(
            (may, "Planned Leave", "Onsite", "FullDay", "Developer user", "ScrumMaster user"),
            (changed.EndDate, changed.Reason, changed.Location, changed.LeaveSlot, changed.CreatedBy, changed.UpdatedBy));

        Assert.Equal(HttpStatusCode.NoContent, (await squad.Lead.DeleteAsync($"/api/leaves/{leave.Id}")).StatusCode);
    }

    [Fact]
    public async Task Leave_NeedsAMemberAndFillsInDefaults()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await Post(squad.Member, "/api/leaves", new SubmitLeaveRequest(Guid.Empty, Today, Today))).StatusCode);

        var leave = await (await Post(squad.Member, "/api/leaves",
            new SubmitLeaveRequest(anna.Id, Today, Today.AddDays(-1), " ", null, " ", "nonsense", "Bob"))).ReadAsync<TeamLeaveDto>();
        Assert.Equal(
            (Today, "Planned Leave", "Offshore", "FullDay", "Bob"),
            (leave.EndDate, leave.Reason, leave.Location, leave.LeaveSlot, leave.CreatedBy));
    }

    [Fact]
    public async Task Capacity_FallsWhenSomebodyIsOnLeave()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        await squad.AddMemberAsync("Bob");
        var sprint = await squad.AddSprintAsync();
        var before = await squad.Member.GetAsync<SprintCapacityDto>($"/api/leaves/capacity/{sprint.Id}");
        await squad.SaveAsync(new TeamLeave { TeamMemberId = anna.Id, StartDate = sprint.StartDate, EndDate = sprint.EndDate, Reason = "Holiday" });

        var after = await squad.Member.GetAsync<SprintCapacityDto>($"/api/leaves/sprint/{sprint.Id}/capacity");

        Assert.True(before.TotalAvailableHours > 0);
        Assert.Equal(before.TotalAvailableHours / 2, after.TotalAvailableHours, 1);
    }
}
