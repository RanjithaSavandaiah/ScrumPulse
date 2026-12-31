namespace ScrumPulse.Tests.Api;

using System.Net;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using Xunit;

public partial class DeliveryApiTests
{
    // Sprints

    [Fact]
    public async Task NewActiveSprint_ReplacesThePreviousActiveOne()
    {
        var squad = await factory.CreateSquadAsync();
        var first = await (await Post(squad.Member, "/api/sprints", NewSprint("First"))).ReadAsync<SprintDto>();
        var second = await (await Post(squad.Member, "/api/sprints", NewSprint("Second"))).ReadAsync<SprintDto>();

        var sprints = await squad.Member.GetAsync<List<SprintDto>>("/api/sprints");

        Assert.False(sprints.Single(sprint => sprint.Id == first.Id).IsActive);
        Assert.True(sprints.Single(sprint => sprint.Id == second.Id).IsActive);
        Assert.Equal("Ship login", second.Goal);
        Assert.Equal(squad.Id, second.TeamId);
    }

    [Fact]
    public async Task Sprint_CannotEndBeforeItStarts()
    {
        var squad = await factory.CreateSquadAsync();
        var sprint = await squad.AddSprintAsync();
        var backwards = new { name = "Backwards", startDate = Today, endDate = Today.AddDays(-1) };

        Assert.Equal(HttpStatusCode.BadRequest, (await Post(squad.Lead, "/api/sprints", backwards)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Put(squad.Lead, $"/api/sprints/{sprint.Id}", backwards)).StatusCode);
    }

    [Fact]
    public async Task Sprint_CanBeActivatedUpdatedAndGivenAConfidenceScore()
    {
        var squad = await factory.CreateSquadAsync();
        var current = await squad.AddSprintAsync("Current");
        var next = await squad.AddSprintAsync("Next", active: false);

        Assert.True((await (await squad.Member.PostAsync($"/api/sprints/{next.Id}/activate", null)).ReadAsync<SprintDto>()).IsActive);

        var updated = await (await Put(squad.Lead, $"/api/sprints/{next.Id}",
            new UpdateSprintRequest(" Renamed ", "Goal", Today, Today.AddDays(13), 25, 10, 6, "Tight", 7.5))).ReadAsync<SprintDto>();
        Assert.Equal(
            ("Renamed", 25, 10, 6, "Tight", 7.5),
            (updated.Name, updated.CommittedStoryPoints, updated.DeliveredStoryPoints, updated.ConfidenceScore, updated.ConfidenceNotes, updated.DailyWorkingHours));

        var kept = await (await Put(squad.Lead, $"/api/sprints/{next.Id}", new { name = "Renamed", startDate = Today, endDate = Today, goal = (string?)null, confidenceScore = 6, dailyWorkingHours = 7.5 })).ReadAsync<SprintDto>();
        Assert.Equal((string.Empty, 6, "Tight", 7.5), (kept.Goal, kept.ConfidenceScore, kept.ConfidenceNotes, kept.DailyWorkingHours));

        var confidence = await (await squad.Member.PostAsync($"/api/sprints/{next.Id}/confidence?score=99&notes=Sure", null)).ReadAsync<SprintDto>();
        Assert.Equal((10, "Sure"), (confidence.ConfidenceScore, confidence.ConfidenceNotes));

        await squad.WithDatabaseAsync(async dbContext => Assert.False((await dbContext.Sprints.FindAsync(current.Id))!.IsActive));
    }

    [Fact]
    public async Task DeletingASprint_KeepsItsRecordsAndActivatesTheLatestRemainingSprint()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var previous = await squad.AddSprintAsync("Previous", active: false);
        var sprint = await squad.AddSprintAsync("Doomed");
        await squad.SaveAsync(
            new WorkItem { Title = "Keep me", SprintId = sprint.Id },
            new TechDebtItem { Title = "Old library", PayoffSprintId = sprint.Id },
            new DailyStandup { TeamMemberId = anna.Id, SprintId = sprint.Id, YesterdaySummary = "a", TodayPlan = "b" },
            new Blocker { Title = "Blocked", Description = "x", RaisedById = anna.Id, SprintId = sprint.Id },
            new RetroCard { Content = "Card", SprintId = sprint.Id },
            new RetroActionItem { Title = "Action", SprintId = sprint.Id },
            new PullRequestReviewLog { AuthorId = anna.Id, SprintId = sprint.Id, PrNumber = "#1", PrTitle = "PR" });

        Assert.Equal(HttpStatusCode.NoContent, (await squad.Lead.DeleteAsync($"/api/sprints/{sprint.Id}")).StatusCode);

        await squad.WithDatabaseAsync(dbContext =>
        {
            Assert.True(Assert.Single(dbContext.Sprints.ToList(), saved => saved.Id == previous.Id).IsActive);
            Assert.Null(Assert.Single(dbContext.WorkItems.ToList()).SprintId);
            Assert.Null(Assert.Single(dbContext.TechDebtItems.ToList()).PayoffSprintId);
            Assert.Null(Assert.Single(dbContext.DailyStandups.ToList()).SprintId);
            Assert.Null(Assert.Single(dbContext.Blockers.ToList()).SprintId);
            Assert.Null(Assert.Single(dbContext.RetroCards.ToList()).SprintId);
            Assert.Null(Assert.Single(dbContext.RetroActionItems.ToList()).SprintId);
            Assert.Null(Assert.Single(dbContext.PullRequestReviewLogs.ToList()).SprintId);
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task DeletingAnInactiveSprint_LeavesTheActiveOneAlone()
    {
        var squad = await factory.CreateSquadAsync();
        var active = await squad.AddSprintAsync("Active");
        var old = await squad.AddSprintAsync("Old", active: false);

        await squad.Lead.DeleteAsync($"/api/sprints/{old.Id}");

        Assert.Equal(active.Id, Assert.Single(await squad.Member.GetAsync<List<SprintDto>>("/api/sprints")).Id);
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
            ["activate sprint"] = await lead.PostAsync($"/api/sprints/{id}/activate", null),
            ["sprint confidence"] = await lead.PostAsync($"/api/sprints/{id}/confidence?score=5", null),
            ["update sprint"] = await Put(lead, $"/api/sprints/{id}", new UpdateSprintRequest("Sprint")),
            ["delete sprint"] = await lead.DeleteAsync($"/api/sprints/{id}"),
            ["update item"] = await Put(lead, $"/api/workitems/{id}", new UpdateWorkItemRequest("A title", Story)),
            ["delete item"] = await lead.DeleteAsync($"/api/workitems/{id}"),
            ["advance item"] = await Post(lead, $"/api/workitems/{id}/advance", new AdvanceStageRequest(WorkItemStatus.InProgress)),
            ["item gates"] = await Post(lead, $"/api/workitems/{id}/quality-gates", new UpdateQualityGatesRequest(true, true, true, true, true, true, true)),
            ["update standup"] = await Put(lead, $"/api/standups/{id}", new SubmitStandupRequest(anna.Id, "Did things", "Do things", null, 4, null)),
            ["delete standup"] = await lead.DeleteAsync($"/api/standups/{id}"),
            ["update blocker"] = await Put(lead, $"/api/blockers/{id}", new CreateBlockerRequest("Blocked", "Waiting", AnyCategory, 24)),
            ["resolve blocker"] = await Post(lead, $"/api/blockers/{id}/resolve", new ResolveBlockerRequest("Fixed")),
            ["delete blocker"] = await lead.DeleteAsync($"/api/blockers/{id}"),
            ["update leave"] = await Put(lead, $"/api/leaves/{id}", new SubmitLeaveRequest(anna.Id, Today, Today)),
            ["delete leave"] = await lead.DeleteAsync($"/api/leaves/{id}")
        };

        Assert.All(responses, call => Assert.True(call.Value.StatusCode == HttpStatusCode.NotFound, $"{call.Key}: {call.Value.StatusCode}"));
    }
}
