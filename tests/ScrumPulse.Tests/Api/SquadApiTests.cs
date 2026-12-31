namespace ScrumPulse.Tests.Api;

using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using ScrumPulse.Api.Controllers;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using Xunit;

/// <summary>Squads, roster, retrospectives, kudos, tech hub and one to one reviews over HTTP.</summary>
public class SquadApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static Task<HttpResponseMessage> Post(HttpClient client, string url, object body) =>
        client.PostAsJsonAsync(url, body, ApiFactory.Json);

    private static Task<HttpResponseMessage> Put(HttpClient client, string url, object body) =>
        client.PutAsJsonAsync(url, body, ApiFactory.Json);

    private static async Task AssertRefusedAsync(HttpResponseMessage response, HttpStatusCode status, string reason)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Contains(reason, (await response.ReadAsync<Dictionary<string, string>>())["message"]);
    }

    // Squads

    [Fact]
    public async Task Squad_CanBeCreatedOnceAndJoinedWithItsCode()
    {
        var squad = await factory.CreateSquadAsync();
        var name = $"Rocket {Guid.NewGuid():N}";
        var key = Guid.NewGuid().ToString();

        async Task<HttpResponseMessage> Create(string? idempotencyKey)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/teams") { Content = JsonContent.Create(new CreateTeamRequest(name)) };
            if (idempotencyKey != null) request.Headers.Add("X-Idempotency-Key", idempotencyKey);
            return await squad.Lead.SendAsync(request);
        }

        var response = await Create(key);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.ReadAsync<TeamDto>();
        Assert.Equal(created.Id, (await (await Create(key)).ReadAsync<TeamDto>()).Id);
        await AssertRefusedAsync(await Create(null), HttpStatusCode.Conflict, "already exists");

        Assert.Equal(created.Id, (await (await Post(squad.Member, "/api/teams/join", new JoinTeamRequest(created.JoinCode))).ReadAsync<TeamDto>()).Id);
        await AssertRefusedAsync(await Post(squad.Member, "/api/teams/join", new JoinTeamRequest("NOSUCHCODE")), HttpStatusCode.NotFound, "No active team found");
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(squad.Lead, "/api/teams", new CreateTeamRequest("     "))).StatusCode);
        Assert.StartsWith("team-", (await (await Post(squad.Lead, "/api/teams", new CreateTeamRequest("日本チーム"))).ReadAsync<TeamDto>()).Slug);
    }

    [Fact]
    public async Task ScrumMaster_WhoSwitchesSquad_WorksInTheNewOne()
    {
        var squad = await factory.CreateSquadAsync();
        var other = await factory.CreateSquadAsync();
        await squad.AddMemberAsync("Anna");

        var switched = await squad.Lead.PutAsync($"/api/auth/squad/{other.Id}", null);
        var session = await switched.ReadAsync<SessionStateResponse>();
        var lead = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        lead.DefaultRequestHeaders.Add("Cookie", Assert.Single(switched.Headers.GetValues("Set-Cookie")).Split(';')[0]);
        await Post(lead, "/api/teammembers", new CreateTeamMemberRequest("Bob", "bob@example.com", RoleType.Developer));

        Assert.Equal((other.Id, "ScrumMaster"), (session.TeamId, session.Role));
        Assert.Equal("Bob", Assert.Single(await other.Member.GetAsync<List<TeamMember>>("/api/teammembers")).Name);
        Assert.Equal("Anna", Assert.Single(await squad.Member.GetAsync<List<TeamMember>>("/api/teammembers")).Name);
        Assert.Equal(HttpStatusCode.NotFound, (await squad.Lead.PutAsync($"/api/auth/squad/{Guid.NewGuid()}", null)).StatusCode);
    }

    [Fact]
    public async Task Member_CannotSwitchSquadRenameItOrMoveColleagues()
    {
        var squad = await factory.CreateSquadAsync();
        var other = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync("Anna");

        var attempts = new[]
        {
            await squad.Member.PutAsync($"/api/auth/squad/{other.Id}", null),
            await Put(squad.Member, $"/api/teams/{squad.Id}", new CreateTeamRequest("Renamed")),
            await Put(squad.Member, $"/api/teammembers/{anna.Id}/squad", new AssignMemberSquadRequest(other.Id))
        };

        Assert.All(attempts, response => Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode));
    }

    [Fact]
    public async Task UnassignedMember_IsVisibleToScrumMastersWhoCanPlaceThem()
    {
        var squad = await factory.CreateSquadAsync();
        var other = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync("Unplaced Anna");
        async Task<bool> Sees(HttpClient client) => (await client.GetAsync<List<TeamMember>>("/api/teammembers?all=true")).Exists(member => member.Id == anna.Id);

        await Put(squad.Lead, $"/api/teammembers/{anna.Id}/squad", new AssignMemberSquadRequest(null));
        Assert.Equal((true, false), (await Sees(other.Lead), await Sees(other.Member)));

        await Put(other.Lead, $"/api/teammembers/{anna.Id}/squad", new AssignMemberSquadRequest(other.Id));
        Assert.Equal((false, true), (await Sees(squad.Lead), await Sees(other.Member)));
    }

    [Fact]
    public async Task JoinCode_IsHiddenFromPeopleOutsideTheSquad()
    {
        var squad = await factory.CreateSquadAsync();
        var other = await factory.CreateSquadAsync();
        var url = $"/api/teams/{squad.Id}";

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(url)).StatusCode);
        Assert.Empty((await other.Member.GetAsync<TeamDto>(url)).JoinCode);
        Assert.Equal(squad.JoinCode, (await squad.Member.GetAsync<TeamDto>(url)).JoinCode);
        Assert.Empty(await factory.CreateClient().GetAsync<List<TeamDto>>("/api/teams"));
    }

    [Fact]
    public async Task Squad_CanBeRenamedAndGivenItsOwnQualityGates()
    {
        var squad = await factory.CreateSquadAsync();
        var url = $"/api/teams/{squad.Id}";

        Assert.Equal("Renamed squad", (await (await Put(squad.Lead, url, new CreateTeamRequest("Renamed squad", "New purpose"))).ReadAsync<TeamDto>()).Name);

        var gates = new ConfigureTeamGatesRequest([new("", "Story is small")], [new(" ", "Docs updated")]);
        Assert.Equal(HttpStatusCode.OK, (await Put(squad.Lead, $"{url}/quality-gates", gates)).StatusCode);
        var saved = await squad.Member.GetAsync<ConfigureTeamGatesRequest>($"{url}/quality-gates");
        Assert.Equal(("Story is small", "Docs updated"), (Assert.Single(saved.DorCriteria).Label, Assert.Single(saved.DodCriteria).Label));
        Assert.NotEmpty(saved.DorCriteria[0].Id);

        var newCode = (await (await squad.Lead.PostAsync($"{url}/join-code", null)).ReadAsync<TeamDto>()).JoinCode;
        Assert.NotEqual(squad.JoinCode, newCode);
    }

    [Fact]
    public async Task UnknownRecords_AreReportedAsNotFound()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var id = Guid.NewGuid();
        var lead = squad.Lead;

        var responses = new Dictionary<string, HttpResponseMessage>
        {
            ["get squad"] = await lead.GetAsync($"/api/teams/{id}"),
            ["rename squad"] = await Put(lead, $"/api/teams/{id}", new CreateTeamRequest("Name")),
            ["change join code"] = await lead.PostAsync($"/api/teams/{id}/join-code", null),
            ["get gates"] = await lead.GetAsync($"/api/teams/{id}/quality-gates"),
            ["set gates"] = await Put(lead, $"/api/teams/{id}/quality-gates", new ConfigureTeamGatesRequest([new("a", "A gate")], [new("b", "B gate")])),
            ["update member"] = await Put(lead, $"/api/teammembers/{id}", new UpdateTeamMemberRequest("Anna", "anna@example.com", RoleType.Developer)),
            ["move member"] = await Put(lead, $"/api/teammembers/{id}/squad", new AssignMemberSquadRequest(squad.Id)),
            ["sign-in code"] = await lead.PostAsync($"/api/teammembers/{id}/sign-in-code", null),
            ["delete member"] = await lead.DeleteAsync($"/api/teammembers/{id}"),
            ["vote card"] = await lead.PostAsync($"/api/retrospectives/cards/{id}/vote", null),
            ["update card"] = await Put(lead, $"/api/retrospectives/cards/{id}", new UpdateRetroCardRequest(null, RetroCategory.Ideas, "Content", null, false)),
            ["delete card"] = await lead.DeleteAsync($"/api/retrospectives/cards/{id}"),
            ["update action"] = await Put(lead, $"/api/retrospectives/actions/{id}", new UpdateRetroActionItemRequest(null, "Action", null, null, false)),
            ["toggle action"] = await lead.PostAsync($"/api/retrospectives/actions/{id}/toggle", null),
            ["delete action"] = await lead.DeleteAsync($"/api/retrospectives/actions/{id}"),
            ["react to kudos"] = await lead.PostAsync($"/api/kudos/{id}/react?emoji=star", null),
            ["resolve debt"] = await Post(lead, $"/api/techhub/debt/{id}/resolve", new ResolveTechDebtRequest()),
            ["update debt"] = await Put(lead, $"/api/techhub/debt/{id}", new UpdateTechDebtRequest("Debt", "Details", TechDebtSeverity.Low, 1, TechDebtStatus.Planned)),
            ["delete debt"] = await lead.DeleteAsync($"/api/techhub/debt/{id}"),
            ["update talk"] = await Put(lead, $"/api/techhub/talks/{id}", new UpdateTechTalkRequest("Topic", anna.Id, DateTime.UtcNow, 30)),
            ["delete talk"] = await lead.DeleteAsync($"/api/techhub/talks/{id}"),
            ["update feedback"] = await Put(lead, $"/api/feedback/{id}", new SubmitMonthlyFeedbackRequest(anna.Id)),
            ["delete feedback"] = await lead.DeleteAsync($"/api/feedback/{id}"),
            ["delete pull request"] = await lead.DeleteAsync($"/api/pullrequests/{id}")
        };

        Assert.All(responses, call => Assert.True(call.Value.StatusCode == HttpStatusCode.NotFound, $"{call.Key}: {call.Value.StatusCode}"));
    }

    // Roster

    [Fact]
    public async Task Member_CanBeAddedUpdatedMovedAndRemoved()
    {
        var squad = await factory.CreateSquadAsync();
        var other = await factory.CreateSquadAsync();

        var added = await (await Post(squad.Member, "/api/teammembers", new CreateTeamMemberRequest("Anna Maria Berg", "anna@example.com"))).ReadAsync<TeamMember>();
        Assert.Equal(("AM", (Guid?)squad.Id), (added.Avatar, added.TeamId));
        var single = await (await Post(squad.Member, "/api/teammembers", new CreateTeamMemberRequest("Bob", "bob@example.com"))).ReadAsync<TeamMember>();
        Assert.Equal("B", single.Avatar);

        var updated = await (await Put(squad.Lead, $"/api/teammembers/{added.Id}",
            new UpdateTeamMemberRequest("Anna Berg", "anna.berg@example.com", RoleType.QaEngineer, "Onsite", "Europe/Oslo", "AB", 5, squad.Id))).ReadAsync<TeamMember>();
        Assert.Equal(("Anna Berg", RoleType.QaEngineer, "AB", 5), (updated.Name, updated.Role, updated.Avatar, updated.ActiveWipLimit));
        var keptAvatar = await (await Put(squad.Lead, $"/api/teammembers/{added.Id}",
            new UpdateTeamMemberRequest("Anna Berg", "anna.berg@example.com", RoleType.QaEngineer))).ReadAsync<TeamMember>();
        Assert.Equal(("AB", (Guid?)squad.Id), (keptAvatar.Avatar, keptAvatar.TeamId));

        await Put(squad.Lead, $"/api/teammembers/{single.Id}/squad", new AssignMemberSquadRequest(other.Id));
        await squad.Lead.DeleteAsync($"/api/teammembers/{added.Id}");

        Assert.Empty(await squad.Member.GetAsync<List<TeamMember>>("/api/teammembers"));
        Assert.Equal("Bob", Assert.Single(await other.Member.GetAsync<List<TeamMember>>("/api/teammembers")).Name);
    }

    [Fact]
    public async Task Roster_CanBeReadForOneSquadOrForAll()
    {
        var squad = await factory.CreateSquadAsync();
        await squad.AddMemberAsync();

        Assert.Single(await squad.Member.GetAsync<List<TeamMember>>($"/api/teammembers?teamId={squad.Id}"));
        Assert.Contains(await squad.Member.GetAsync<List<TeamMember>>("/api/teammembers?all=true"), member => member.TeamId == squad.Id);
    }

    // Retrospectives

    [Fact]
    public async Task RetroCard_CanBeAddedVotedChangedAndDeleted()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var bob = await squad.AddMemberAsync("Bob");
        var sprint = await squad.AddSprintAsync();

        var card = await (await Post(squad.Member, "/api/retrospectives/cards", new CreateRetroCardRequest(sprint.Id, RetroCategory.WentWell, "Good reviews", anna.Id, false))).ReadAsync<RetroCardDto>();
        Assert.Equal("Anna", card.AuthorName);
        Assert.Equal(card.UpvotesCount + 1, (await (await squad.Member.PostAsync($"/api/retrospectives/cards/{card.Id}/vote", null)).ReadAsync<RetroCardDto>()).UpvotesCount);

        var url = $"/api/retrospectives/cards/{card.Id}";
        var changed = await (await Put(squad.Member, url, new UpdateRetroCardRequest(sprint.Id, RetroCategory.Ideas, "Better reviews", bob.Id, false))).ReadAsync<RetroCardDto>();
        Assert.Equal((RetroCategory.Ideas, "Better reviews", "Bob"), (changed.Category, changed.Content, changed.AuthorName));

        var hidden = await (await Put(squad.Member, url, new UpdateRetroCardRequest(sprint.Id, RetroCategory.Ideas, "Better reviews", bob.Id, true))).ReadAsync<RetroCardDto>();
        Assert.Equal(((Guid?)null, "Anonymous"), (hidden.AuthorId, hidden.AuthorName));
        await squad.WithDatabaseAsync(dbContext =>
        {
            Assert.Null(Assert.Single(dbContext.RetroCards.ToList()).AuthorId);
            return Task.CompletedTask;
        });

        Assert.Single(await squad.Member.GetAsync<List<RetroCardDto>>($"/api/retrospectives/cards?sprintId={sprint.Id}"));
        Assert.Equal(HttpStatusCode.NoContent, (await squad.Lead.DeleteAsync(url)).StatusCode);
    }

    [Fact]
    public async Task RetroAction_CanBeAssignedCompletedAndDeleted()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var bob = await squad.AddMemberAsync("Bob");
        var sprint = await squad.AddSprintAsync();

        var action = await (await Post(squad.Member, "/api/retrospectives/actions", new CreateRetroActionItemRequest(sprint.Id, "Shorter standups", anna.Id, null))).ReadAsync<RetroActionItemDto>();
        Assert.Equal(("Anna", false), (action.AssigneeName, action.IsCompleted));

        var url = $"/api/retrospectives/actions/{action.Id}";
        var changed = await (await Put(squad.Member, url, new UpdateRetroActionItemRequest(sprint.Id, "Much shorter standups", bob.Id, null, false))).ReadAsync<RetroActionItemDto>();
        Assert.Equal(("Much shorter standups", "Bob"), (changed.Title, changed.AssigneeName));
        Assert.True((await (await squad.Member.PostAsync($"{url}/toggle", null)).ReadAsync<RetroActionItemDto>()).IsCompleted);

        Assert.Single(await squad.Member.GetAsync<List<RetroActionItemDto>>($"/api/retrospectives/actions?sprintId={sprint.Id}"));
        Assert.Equal(HttpStatusCode.NoContent, (await squad.Lead.DeleteAsync(url)).StatusCode);
        Assert.Empty(await squad.Member.GetAsync<List<RetroActionItemDto>>("/api/retrospectives/actions"));
    }

    // Kudos

    [Fact]
    public async Task Kudos_CountsReactionsHoweverTheyAreSent()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var bob = await squad.AddMemberAsync("Bob");
        var kudos = await (await Post(squad.Member, "/api/kudos", new SendKudosRequest(anna.Id, bob.Id, BadgeType.TeamPlayer, "Thanks for the help"))).ReadAsync<KudosDto>();
        Assert.Equal(("Anna", "Bob"), (kudos.SenderName, kudos.ReceiverName));
        var url = $"/api/kudos/{kudos.Id}/react";

        await squad.Member.PostAsync($"{url}?emoji=star", null);
        await Post(squad.Member, url, new ReactToKudosRequest(ReactionType: "star"));
        await Post(squad.Member, url, new ReactToKudosRequest(Emoji: "heart"));
        await squad.Member.PostAsync(url, null);

        var reactions = Assert.Single(await squad.Member.GetAsync<List<KudosDto>>("/api/kudos")).ReactionEmojis;
        Assert.Equal((2, 1, 1), (reactions["star"], reactions["heart"], reactions["rocket"]));
    }

    // Tech hub

    [Fact]
    public async Task TechDebt_CanBeLoggedPlannedResolvedAndDeleted()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();

        var debt = await (await Post(squad.Member, "/api/techhub/debt", new CreateTechDebtRequest("Old library", "Out of support", AssigneeId: anna.Id, Status: TechDebtStatus.InProgress))).ReadAsync<TechDebtItemDto>();
        Assert.Equal(("Anna", TechDebtStatus.InProgress), (debt.AssigneeName, debt.Status));
        var unassigned = await (await Post(squad.Member, "/api/techhub/debt", new CreateTechDebtRequest("Slow build", "Takes too long"))).ReadAsync<TechDebtItemDto>();

        var url = $"/api/techhub/debt/{unassigned.Id}";
        var planned = await (await Put(squad.Member, url, new UpdateTechDebtRequest("Slow build", "Takes 20 minutes", TechDebtSeverity.High, 16, TechDebtStatus.Planned, null, anna.Id))).ReadAsync<TechDebtItemDto>();
        Assert.Equal((TechDebtStatus.Planned, 16, "Anna"), (planned.Status, planned.EstimatedHours, planned.AssigneeName));
        var cleared = await (await Put(squad.Member, url, new UpdateTechDebtRequest("Slow build", "Takes 20 minutes", TechDebtSeverity.High, 16, TechDebtStatus.Planned))).ReadAsync<TechDebtItemDto>();
        Assert.Null(cleared.AssigneeId);

        Assert.Equal(TechDebtStatus.Deferred, (await (await Post(squad.Member, $"{url}/resolve", new ResolveTechDebtRequest(TechDebtStatus.Deferred))).ReadAsync<TechDebtItemDto>()).Status);
        Assert.Equal(TechDebtStatus.Resolved, (await (await squad.Member.PostAsync($"{url}/resolve", null)).ReadAsync<TechDebtItemDto>()).Status);

        Assert.Equal(HttpStatusCode.NoContent, (await squad.Lead.DeleteAsync(url)).StatusCode);
        Assert.Equal("Old library", Assert.Single(await squad.Member.GetAsync<List<TechDebtItemDto>>("/api/techhub/debt")).Title);
    }

    [Fact]
    public async Task TechTalk_CanBeLoggedChangedAndDeleted()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var bob = await squad.AddMemberAsync("Bob");
        var date = new DateTime(2025, 5, 12, 0, 0, 0, DateTimeKind.Utc);

        var talk = await (await Post(squad.Member, "/api/techhub/talks", new CreateTechTalkRequest("Signals", anna.Id))).ReadAsync<TechTalkLogDto>();
        Assert.Equal("Anna", talk.PresenterName);
        Assert.Equal(DateTime.UtcNow, talk.TalkDate, TimeSpan.FromMinutes(1));
        Assert.Equal(date, (await (await Post(squad.Member, "/api/techhub/talks", new CreateTechTalkRequest("Caching", anna.Id, date))).ReadAsync<TechTalkLogDto>()).TalkDate);

        var url = $"/api/techhub/talks/{talk.Id}";
        var changed = await (await Put(squad.Member, url, new UpdateTechTalkRequest("Signals in depth", bob.Id, date, 45, "Use computed", "https://example.com/slides"))).ReadAsync<TechTalkLogDto>();
        Assert.Equal(("Signals in depth", "Bob", 45), (changed.Topic, changed.PresenterName, changed.DurationMinutes));

        Assert.Equal(HttpStatusCode.NoContent, (await squad.Lead.DeleteAsync(url)).StatusCode);
        Assert.Equal("Caching", Assert.Single(await squad.Member.GetAsync<List<TechTalkLogDto>>("/api/techhub/talks")).Topic);
    }

    // One to one reviews

    [Fact]
    public async Task OneToOneReview_KeepsUntouchedFieldsWhenItIsChanged()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var bob = await squad.AddMemberAsync("Bob");

        var full = await (await Post(squad.Lead, "/api/feedback", new SubmitMonthlyFeedbackRequest(
            anna.Id, "2025-05", " Great month ", "Steady", "Happy client", "Learned a lot", 4, 2, "Mentor Bob", "Lead a talk"))).ReadAsync<MonthlyFeedbackDto>();
        Assert.Equal(("Anna", "2025-05", "Great month", "Medium Risk"), (full.TeamMemberName, full.MonthYear, full.ScrumMasterFeedback, full.AiBurnoutRiskAssessment));

        var url = $"/api/feedback/{full.Id}";
        var partly = await (await Put(squad.Lead, url, new SubmitMonthlyFeedbackRequest(anna.Id, SmRating: 0, HappinessIndex: 5))).ReadAsync<MonthlyFeedbackDto>();
        Assert.Equal(
            ("2025-05", "Great month", "Steady", "Happy client", "Learned a lot", "Mentor Bob", "Lead a talk"),
            (partly.MonthYear, partly.ScrumMasterFeedback, partly.CdlFeedback, partly.ClientFeedback, partly.SelfReflection, partly.ActionItems, partly.NextMonthGoals));
        Assert.Equal((5, 5, "Low Risk"), (partly.SmRating, partly.HappinessIndex, partly.AiBurnoutRiskAssessment));

        var rewritten = await (await Put(squad.Lead, url, new SubmitMonthlyFeedbackRequest(
            bob.Id, "2025-06", "a", "b", "c", "d", 3, 0, "e", "f"))).ReadAsync<MonthlyFeedbackDto>();
        Assert.Equal(
            ("Bob", "2025-06", "a", "b", "c", "d", "e", "f"),
            (rewritten.TeamMemberName, rewritten.MonthYear, rewritten.ScrumMasterFeedback, rewritten.CdlFeedback, rewritten.ClientFeedback, rewritten.SelfReflection, rewritten.ActionItems, rewritten.NextMonthGoals));

        Assert.Single(await squad.Lead.GetAsync<List<MonthlyFeedbackDto>>($"/api/feedback?memberId={bob.Id}"));
        Assert.Equal(HttpStatusCode.NoContent, (await squad.Lead.DeleteAsync(url)).StatusCode);
        Assert.Empty(await squad.Lead.GetAsync<List<MonthlyFeedbackDto>>("/api/feedback"));
    }

    [Fact]
    public async Task OneToOneReview_FillsInDefaultsWhenLeftBlank()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();

        var saved = await (await Post(squad.Lead, "/api/feedback", new SubmitMonthlyFeedbackRequest(anna.Id, SmRating: 0, HappinessIndex: 0))).ReadAsync<MonthlyFeedbackDto>();

        Assert.Equal((DateTime.UtcNow.ToString("yyyy-MM"), 5, 5, string.Empty), (saved.MonthYear, saved.SmRating, saved.HappinessIndex, saved.ScrumMasterFeedback));

        // Every screen shows the ratings as "of 5".
        var tooHigh = await Post(squad.Lead, "/api/feedback", new SubmitMonthlyFeedbackRequest(anna.Id, SmRating: 6));
        Assert.Equal(HttpStatusCode.BadRequest, tooHigh.StatusCode);
    }
}
