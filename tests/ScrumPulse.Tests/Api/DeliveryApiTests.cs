namespace ScrumPulse.Tests.Api;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using Xunit;

/// <summary>Sprints, work items, standups, blockers and leave over HTTP.</summary>
public partial class DeliveryApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const BlockerCategory AnyCategory = default;

    private const string Story = "As a user I want this\n**Acceptance Criteria (DoR):** It works";

    private static readonly DateTime Today = DateTime.UtcNow.Date;

    private static Task<HttpResponseMessage> Post(HttpClient client, string url, object body) =>
        client.PostAsJsonAsync(url, body, ApiFactory.Json);

    private static Task<HttpResponseMessage> Put(HttpClient client, string url, object body) =>
        client.PutAsJsonAsync(url, body, ApiFactory.Json);

    private static CreateSprintRequest NewSprint(string name) => new(name, " Ship login ", Today, Today.AddDays(13), true, 20);

    private static CreateWorkItemRequest NewItem(string title, Guid? assigneeId = null) =>
        new(title, Story, StoryPoints: 5, AssigneeId: assigneeId);

    // Work items

    [Fact]
    public async Task WorkItem_MovesThroughEveryStageToDone()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var bob = await squad.AddMemberAsync("Bob");
        var item = await (await Post(squad.Member, "/api/workitems", NewItem(" Login page ", anna.Id))).ReadAsync<WorkItemDto>();
        Assert.Equal(("Login page", "Anna", WorkItemStatus.Backlog, "main"), (item.Title, item.AssigneeName, item.Status, item.TargetBranch));

        async Task<WorkItemDto> Advance(AdvanceStageRequest request)
        {
            var response = await Post(squad.Member, $"/api/workitems/{item.Id}/advance", request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await response.ReadAsync<WorkItemDto>();
        }

        Assert.NotNull((await Advance(new(WorkItemStatus.InProgress))).PickedUpAtUtc);

        var withPr = await Advance(new(WorkItemStatus.PrCreated, PrNumber: "#7", PrUrl: "https://example.com/pr/7"));
        Assert.Equal(("#7", "https://example.com/pr/7"), (withPr.PrNumber, withPr.PrUrl));

        Assert.Equal(bob.Id, (await Advance(new(WorkItemStatus.PrApproved, ReviewerId: bob.Id))).PrReviewerId);
        Assert.True((await Advance(new(WorkItemStatus.Merged))).DodMergedToMaster);
        Assert.NotNull((await Advance(new(WorkItemStatus.InQa))).QaStartedAtUtc);

        var done = await Advance(new(WorkItemStatus.Done));
        Assert.Equal(WorkItemStatus.Done, done.Status);
        Assert.NotNull(done.CompletedAtUtc);
        Assert.Equal((false, false), (done.DodUnitTestsPassed, done.DodStagingVerified));
    }

    [Fact]
    public async Task PeopleWorkingAtTheSameMoment_DoNotOverwriteEachOther()
    {
        const int people = 8;
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var sprint = await squad.AddSprintAsync();
        async Task<T[]> AllAtOnce<T>(Func<int, Task<HttpResponseMessage>> send) =>
            await Task.WhenAll(Enumerable.Range(0, people).Select(async person => await (await send(person)).EnsureSuccessStatusCode().ReadAsync<T>()));

        var items = await AllAtOnce<WorkItemDto>(person => Post(squad.Member, "/api/workitems", NewItem($"Item {person}") with { SprintId = sprint.Id, StoryPoints = 2 }));
        Assert.Equal(people, items.Select(item => item.Key).Distinct().Count());

        await AllAtOnce<WorkItemDto>(person => Post(squad.Member, $"/api/workitems/{items[person].Id}/advance", new AdvanceStageRequest(WorkItemStatus.Done)));
        Assert.Equal(people * 2, Assert.Single(await squad.Member.GetAsync<List<SprintDto>>("/api/sprints")).DeliveredStoryPoints);

        var card = new RetroCard { SprintId = sprint.Id, Content = "Pairing", AuthorId = anna.Id };
        var kudos = new KudosCard { SenderId = anna.Id, ReceiverId = anna.Id, Message = "Thanks" };
        await squad.SaveAsync(card, kudos);
        await AllAtOnce<object>(_ => squad.Member.PostAsync($"/api/retrospectives/cards/{card.Id}/vote", null));
        await AllAtOnce<object>(_ => squad.Member.PostAsync($"/api/kudos/{kudos.Id}/react?emoji=rocket", null));
        await squad.WithDatabaseAsync(async dbContext =>
        {
            Assert.Equal(people, (await dbContext.RetroCards.SingleAsync()).UpvotesCount);
            Assert.Equal($$"""{"rocket":{{people}}}""", (await dbContext.KudosCards.SingleAsync()).ReactionEmojisJson);
        });
    }

    [Fact]
    public async Task Reactions_AreLimitedInLengthAndKind()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var kudos = new KudosCard { SenderId = anna.Id, ReceiverId = anna.Id, Message = "Thanks" };
        await squad.SaveAsync(kudos);

        Assert.Equal(HttpStatusCode.BadRequest, (await squad.Member.PostAsync($"/api/kudos/{kudos.Id}/react?emoji={new string('x', 33)}", null)).StatusCode);
        for (var kind = 0; kind < 22; kind++) await squad.Member.PostAsync($"/api/kudos/{kudos.Id}/react?emoji=kind{kind}", null);

        await squad.WithDatabaseAsync(async dbContext =>
            Assert.Equal(20, JsonSerializer.Deserialize<Dictionary<string, int>>((await dbContext.KudosCards.SingleAsync()).ReactionEmojisJson)!.Count));
    }

    [Fact]
    public async Task RepeatedRequest_IsAnsweredFromItsOwnSquadOnly()
    {
        var squad = await factory.CreateSquadAsync();
        var other = await factory.CreateSquadAsync();
        static async Task<WorkItemDto> Create(HttpClient client, string title)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/workitems") { Content = JsonContent.Create(NewItem(title), options: ApiFactory.Json) };
            request.Headers.Add("X-Idempotency-Key", "same-key");
            return await (await client.SendAsync(request)).ReadAsync<WorkItemDto>();
        }

        var first = await Create(squad.Member, "Secret plan");

        Assert.Equal(first.Id, (await Create(squad.Member, "Secret plan, sent again")).Id);
        Assert.Equal("Ours", (await Create(other.Member, "Ours")).Title);
    }

    [Fact]
    public async Task JsonExport_ContainsTheItemsOfASprint()
    {
        var squad = await factory.CreateSquadAsync();
        var sprint = await squad.AddSprintAsync();
        await squad.SaveAsync(new WorkItem { Key = "SP-1", Title = "Login page", SprintId = sprint.Id });

        var export = await squad.Lead.GetAsync<JsonElement>("/api/executive-reports/export-json");

        Assert.Equal("Login page", export.GetProperty("Sprints")[0].GetProperty("WorkItems")[0].GetProperty("Title").GetString());
    }

    [Fact]
    public async Task ExportedTitle_IsNotRunAsAFormulaByExcel()
    {
        var squad = await factory.CreateSquadAsync();
        var sprint = await squad.AddSprintAsync();
        await squad.SaveAsync(new WorkItem { Key = "SP-1", Title = "=HYPERLINK(\"https://evil.example\")", SprintId = sprint.Id });

        Assert.Contains("\"'=HYPERLINK(\"\"https://evil.example\"\")\"", await squad.Lead.GetStringAsync($"/api/executive-reports/sprint/{sprint.Id}/export-csv"));
    }

    [Fact]
    public async Task NumberOfAWorkItem_IsNotGivenOutTwice()
    {
        var squad = await factory.CreateSquadAsync();
        async Task<WorkItemDto> Create(string title) => await (await Post(squad.Member, "/api/workitems", NewItem(title))).ReadAsync<WorkItemDto>();
        var first = await Create("First");
        var second = await Create("Second");
        Assert.Equal(("SP-101", "SP-102"), (first.Key, second.Key));

        (await squad.Lead.DeleteAsync($"/api/workitems/{first.Id}")).EnsureSuccessStatusCode();

        Assert.Equal("SP-103", (await Create("Third")).Key);
    }

    [Fact]
    public async Task NumberOfAWorkItem_FollowsTheHighestNumberAndIgnoresImportedKeys()
    {
        var squad = await factory.CreateSquadAsync();
        await squad.SaveAsync(
            new WorkItem { Key = "SP-999", Title = "Sorts last as text" },
            new WorkItem { Key = "SP-1000", Title = "Highest" },
            new WorkItem { Key = "ZZ-70000", Title = "Imported" });

        var created = await (await Post(squad.Member, "/api/workitems", NewItem("Next"))).ReadAsync<WorkItemDto>();

        Assert.Equal("SP-1001", created.Key);
    }

    [Fact]
    public async Task FinishingWork_AddsItsPointsToTheSprint()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var sprint = await squad.AddSprintAsync();
        var item = new WorkItem { Title = "Login", SprintId = sprint.Id, StoryPoints = 5, AssigneeId = anna.Id };
        await squad.SaveAsync(item);

        await Post(squad.Member, $"/api/workitems/{item.Id}/advance", new AdvanceStageRequest(WorkItemStatus.Done));

        Assert.Equal(5, Assert.Single(await squad.Member.GetAsync<List<SprintDto>>("/api/sprints")).DeliveredStoryPoints);
    }

    [Fact]
    public async Task FinishedWork_CannotBeFinishedOrMovedAgain()
    {
        var squad = await factory.CreateSquadAsync();
        var sprint = await squad.AddSprintAsync();
        var item = new WorkItem { Key = "SP-9", Title = "Login", SprintId = sprint.Id, StoryPoints = 5, Status = WorkItemStatus.InQa };
        await squad.SaveAsync(item);
        Task<HttpResponseMessage> Advance(WorkItemStatus status) => Post(squad.Member, $"/api/workitems/{item.Id}/advance", new AdvanceStageRequest(status));

        // Sent together, as with a double click or two people on the same call.
        var responses = await Task.WhenAll(Advance(WorkItemStatus.Done), Advance(WorkItemStatus.Done));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.BadRequest], responses.Select(response => response.StatusCode).Order());

        foreach (var status in new[] { WorkItemStatus.Done, WorkItemStatus.InProgress })
        {
            var refused = await Advance(status);
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Contains("SP-9 is already done", await refused.Content.ReadAsStringAsync());
        }

        Assert.Equal(5, Assert.Single(await squad.Member.GetAsync<List<SprintDto>>("/api/sprints")).DeliveredStoryPoints);
    }

    [Theory]
    [InlineData(null, null, "number and link")]
    [InlineData("#7", " ", "number and link")]
    [InlineData(" ", "https://example.com/pr/7", "number and link")]
    [InlineData("#7", "example.com/pr/7", "full web address")]
    [InlineData("#7", "javascript:alert(1)", "full web address")]
    public async Task PullRequestStage_NeedsARealPullRequest(string? number, string? url, string reason)
    {
        var squad = await factory.CreateSquadAsync();
        var item = new WorkItem { Title = "Login", Status = WorkItemStatus.InProgress };
        await squad.SaveAsync(item);

        var response = await Post(squad.Member, $"/api/workitems/{item.Id}/advance", new AdvanceStageRequest(WorkItemStatus.PrCreated, PrNumber: number, PrUrl: url));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(reason, await response.Content.ReadAsStringAsync());
        await squad.WithDatabaseAsync(dbContext =>
        {
            Assert.Equal((WorkItemStatus.InProgress, null, null), dbContext.WorkItems.Select(saved => new { saved.Status, saved.PrNumber, saved.PrUrl }).AsEnumerable().Select(saved => (saved.Status, saved.PrNumber, saved.PrUrl)).Single());
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task PullRequestStage_KeepsThePullRequestAnItemAlreadyHas()
    {
        var squad = await factory.CreateSquadAsync();
        var item = new WorkItem { Title = "Login", Status = WorkItemStatus.InProgress, PrNumber = "#7", PrUrl = "https://example.com/pr/7" };
        await squad.SaveAsync(item);

        var saved = await (await Post(squad.Member, $"/api/workitems/{item.Id}/advance", new AdvanceStageRequest(WorkItemStatus.PrCreated))).ReadAsync<WorkItemDto>();

        Assert.Equal((WorkItemStatus.PrCreated, "#7", "https://example.com/pr/7"), (saved.Status, saved.PrNumber, saved.PrUrl));
    }

    [Fact]
    public async Task ReturningToAnEarlierStage_KeepsTheFirstTimestamps()
    {
        var squad = await factory.CreateSquadAsync();
        var first = Today.AddDays(-3);
        var item = new WorkItem { Title = "Reopened", PickedUpAtUtc = first, PrCreatedAtUtc = first, PrApprovedAtUtc = first, PrMergedAtUtc = first, QaStartedAtUtc = first };
        await squad.SaveAsync(item);

        foreach (var stage in new[] { WorkItemStatus.InQa, WorkItemStatus.Merged, WorkItemStatus.PrApproved, WorkItemStatus.PrCreated, WorkItemStatus.InProgress })
        {
            await Post(squad.Member, $"/api/workitems/{item.Id}/advance", new AdvanceStageRequest(stage));
        }

        await squad.WithDatabaseAsync(dbContext =>
        {
            var saved = Assert.Single(dbContext.WorkItems.ToList());
            Assert.Equal(WorkItemStatus.InProgress, saved.Status);
            Assert.All(
                [saved.PickedUpAtUtc, saved.PrCreatedAtUtc, saved.PrApprovedAtUtc, saved.PrMergedAtUtc, saved.QaStartedAtUtc],
                stamp => Assert.Equal(first, stamp));
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task CompletingAnUnknownItem_IsRejected()
    {
        var squad = await factory.CreateSquadAsync();

        var response = await Post(squad.Member, $"/api/workitems/{Guid.NewGuid()}/advance", new AdvanceStageRequest(WorkItemStatus.Done));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RepeatedCreate_DoesNotAddASecondItem()
    {
        var squad = await factory.CreateSquadAsync();
        var key = Guid.NewGuid().ToString();

        async Task<WorkItemDto> Create(string title, string? idempotencyKey)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/workitems") { Content = JsonContent.Create(NewItem(title), options: ApiFactory.Json) };
            if (idempotencyKey != null) request.Headers.Add("X-Idempotency-Key", idempotencyKey);
            return await (await squad.Member.SendAsync(request)).ReadAsync<WorkItemDto>();
        }

        var original = await Create("Retried by the network", key);
        Assert.Equal(original.Id, (await Create("Retried by the network", key)).Id);

        var clicked = await Create("Clicked twice", null);
        Assert.Equal(clicked.Id, (await Create("Clicked twice", null)).Id);
    }

    [Fact]
    public async Task WorkItem_NeedsATitle()
    {
        var squad = await factory.CreateSquadAsync();
        var item = new WorkItem { Title = "Existing" };
        await squad.SaveAsync(item);

        Assert.Equal(HttpStatusCode.BadRequest, (await Post(squad.Member, "/api/workitems", NewItem("     "))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Put(squad.Member, $"/api/workitems/{item.Id}", new UpdateWorkItemRequest("     "))).StatusCode);
    }

    [Fact]
    public async Task WorkItem_CanBeUpdatedCheckedAndDeleted()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var item = new WorkItem { Title = "Original", PrNumber = "#1" };
        await squad.SaveAsync(item);
        var url = $"/api/workitems/{item.Id}";

        var updated = await (await Put(squad.Member, url, new UpdateWorkItemRequest(
            "Changed title", "Now with details", WorkItemType.Bug, PriorityLevel.High, 8, anna.Id,
            PrUrl: "https://example.com/pr/1", PrBranch: "feature/x", TargetBranch: "develop", EstimatedHours: 12))).ReadAsync<WorkItemDto>();
        Assert.Equal(
            ("Changed title", 8, "Anna", "#1", "https://example.com/pr/1", "feature/x", "develop", 12d),
            (updated.Title, updated.StoryPoints, updated.AssigneeName, updated.PrNumber, updated.PrUrl, updated.PrBranch, updated.TargetBranch, updated.EstimatedHours));

        var renumbered = await (await Put(squad.Member, url, new UpdateWorkItemRequest("Changed title", Story, PrNumber: "#2"))).ReadAsync<WorkItemDto>();
        Assert.Equal(("#2", "develop"), (renumbered.PrNumber, renumbered.TargetBranch));

        var gates = await (await Post(squad.Member, $"{url}/quality-gates",
            new UpdateQualityGatesRequest(true, false, true, false, true, false, true, new() { ["custom-1"] = true }))).ReadAsync<WorkItemDto>();
        Assert.True(gates.QualityGateResults!["custom-1"]);
        Assert.True(gates.QualityGateResults["dor-ac"]);
        Assert.False(gates.QualityGateResults["dod-tests"]);

        Assert.Equal(HttpStatusCode.Forbidden, (await squad.Member.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await squad.Lead.DeleteAsync(url)).StatusCode);
        Assert.Empty(await squad.Member.GetAsync<List<WorkItemDto>>("/api/workitems"));
    }

    [Fact]
    public async Task WorkItems_CanBeFilteredAndPaged()
    {
        var squad = await factory.CreateSquadAsync();
        await squad.SaveAsync([.. Enumerable.Range(1, 5).Select(number => new WorkItem
        {
            Title = $"Item {number}",
            Status = number == 1 ? WorkItemStatus.Done : WorkItemStatus.Backlog,
            CreatedAtUtc = Today.AddHours(number)
        })]);

        async Task<string[]> Titles(string query) =>
            [.. (await squad.Member.GetAsync<List<WorkItemDto>>($"/api/workitems?{query}")).Select(item => item.Title)];

        Assert.Equal(["Item 5", "Item 4"], await Titles("pageSize=2"));
        Assert.Equal(["Item 1"], await Titles("page=3&pageSize=2"));
        Assert.Equal(["Item 1"], await Titles("status=Done"));
    }
}
