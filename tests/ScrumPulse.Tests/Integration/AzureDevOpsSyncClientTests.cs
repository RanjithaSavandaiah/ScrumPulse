namespace ScrumPulse.Tests.Integration;

using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.Integration;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure;
using ScrumPulse.Infrastructure.Integration;
using Xunit;

public partial class AzureDevOpsSyncClientTests
{
    private const string Org = "https://dev.azure.com/fika";

    private static BoardConnection Connection(
        string? credential = "enc:pat",
        BoardAssigneeFilter filter = BoardAssigneeFilter.RosterMembersOnly,
        ContentSensitivityPolicy policy = ContentSensitivityPolicy.MetricsOnly,
        string? areaPath = null) => new()
    {
        OrganizationUrl = Org + "/",
        ProjectName = "O'Project",
        TeamOrAreaPath = areaPath,
        EncryptedCredential = credential,
        AssigneeFilter = filter,
        ContentPolicy = policy
    };

    private static (AzureDevOpsSyncClient Client, RoutingHandler Handler) Create(
        Func<HttpRequestMessage, HttpResponseMessage> route)
    {
        var handler = new RoutingHandler(route);
        var client = new AzureDevOpsSyncClient(
            new HttpClient(handler),
            new PrefixProtector(),
            NullLogger<AzureDevOpsSyncClient>.Instance);
        return (client, handler);
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task TestConnection_WithoutCredential_ReturnsGuidance()
    {
        var (client, handler) = Create(_ => Json("{}"));

        var result = await client.TestConnectionAsync(Connection(credential: null));

        Assert.Contains("No access token", result);
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, null)]
    [InlineData(HttpStatusCode.Unauthorized, "rejected the token")]
    [InlineData(HttpStatusCode.NonAuthoritativeInformation, "rejected the token")]
    [InlineData(HttpStatusCode.Forbidden, "lacks permission")]
    [InlineData(HttpStatusCode.NotFound, "was not found")]
    [InlineData(HttpStatusCode.BadGateway, "returned 502")]
    public async Task TestConnection_MapsStatusCodes(HttpStatusCode status, string? expected)
    {
        var (client, handler) = Create(_ => Json("{}", status));

        var result = await client.TestConnectionAsync(Connection());

        if (expected is null)
        {
            Assert.Null(result);
        }
        else
        {
            Assert.Contains(expected, result);
        }

        var request = Assert.Single(handler.Requests);
        Assert.Equal($"{Org}/_apis/projects?api-version=7.1", request.Url);
        Assert.Equal("Basic", request.AuthScheme);
        Assert.Equal(Convert.ToBase64String(Encoding.ASCII.GetBytes(":pat")), request.AuthParameter);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, 2, null, 3)]
    [InlineData(HttpStatusCode.ServiceUnavailable, 9, "returned 503", 3)]
    [InlineData(HttpStatusCode.Unauthorized, 9, "rejected the token", 1)]
    public async Task ShortOutage_IsRetriedButARejectionIsNot(HttpStatusCode failure, int failures, string? expected, int expectedRequests)
    {
        var handler = new RoutingHandler(_ => failures-- > 0 ? Json("{}", failure) : Json("{}"));
        var services = new ServiceCollection().AddLogging().AddInfrastructureServices(new ConfigurationBuilder().Build());
        services.AddSingleton<ICredentialProtector>(new PrefixProtector());
        services.AddHttpClient(nameof(AzureDevOpsSyncClient)).ConfigurePrimaryHttpMessageHandler(() => handler);
        await using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<IBoardSyncClient>().TestConnectionAsync(Connection());

        Assert.Equal(expected is null, result is null);
        Assert.Contains(expected ?? "", result ?? "");
        Assert.Equal(expectedRequests, handler.Requests.Count);
    }

    [Fact]
    public async Task TestConnection_NetworkFailure_ReturnsFriendlyMessage()
    {
        var (client, _) = Create(_ => throw new HttpRequestException("boom"));

        var result = await client.TestConnectionAsync(Connection());

        Assert.Contains("Could not reach Azure DevOps", result);
    }

    [Fact]
    public async Task TestConnection_Cancellation_Propagates()
    {
        var (client, _) = Create(_ => throw new OperationCanceledException());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.TestConnectionAsync(Connection()));
    }

    [Fact]
    public async Task FetchWorkItems_WithoutCredential_ReturnsEmpty()
    {
        var (client, handler) = Create(_ => Json("{}"));

        var result = await client.FetchWorkItemsAsync(Connection(credential: "   "), ["a"], null);

        Assert.Empty(result);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task FetchWorkItems_UndecryptableCredential_ReturnsEmpty()
    {
        var (client, handler) = Create(_ => Json("{}"));

        var result = await client.FetchWorkItemsAsync(Connection(credential: "garbage"), ["a"], null);

        Assert.Empty(result);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task FetchWorkItems_WiqlFailure_ReturnsEmpty()
    {
        var (client, _) = Create(_ => Json("{}", HttpStatusCode.BadRequest));

        var result = await client.FetchWorkItemsAsync(Connection(), ["a"], null);

        Assert.Empty(result);
    }

    [Fact]
    public async Task FetchWorkItems_NoMatches_ReturnsEmpty()
    {
        var (client, handler) = Create(_ => Json("""{"workItems":[]}"""));

        var result = await client.FetchWorkItemsAsync(Connection(), ["a"], null);

        Assert.Empty(result);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task FetchWorkItems_BuildsEscapedWiqlWithAllFilters()
    {
        var (client, handler) = Create(_ => Json("""{"workItems":[]}"""));

        await client.FetchWorkItemsAsync(
            Connection(areaPath: "Area/O'Team"),
            ["anna@fika.se", " ", "O'Brien"],
            new DateTime(2025, 3, 4));

        var wiql = System.Text.Json.JsonElement.Parse(handler.Requests.Single().Body!).GetProperty("query").GetString()!;
        Assert.Contains("[System.TeamProject] = 'O''Project'", wiql);
        Assert.Contains("[System.AreaPath] UNDER 'Area/O''Team'", wiql);
        Assert.Contains("[System.ChangedDate] >= '2025-03-04'", wiql);
        Assert.Contains("[System.AssignedTo] IN ('anna@fika.se', 'O''Brien')", wiql);
        Assert.StartsWith($"{Org}/O'Project/_apis/wit/wiql", handler.Requests.Single().Url.Replace("%27", "'"));
    }

    [Fact]
    public async Task FetchWorkItems_AllTeamFilter_OmitsAssigneeClause()
    {
        var (client, handler) = Create(_ => Json("""{"workItems":[]}"""));

        await client.FetchWorkItemsAsync(Connection(filter: BoardAssigneeFilter.EveryoneInAreaPath), ["anna"], null);

        Assert.DoesNotContain("AssignedTo", handler.Requests.Single().Body);
    }

    [Fact]
    public async Task FetchWorkItems_RosterOfBlanks_OmitsAssigneeClause()
    {
        var (client, handler) = Create(_ => Json("""{"workItems":[]}"""));

        await client.FetchWorkItemsAsync(Connection(), [" ", ""], null);

        Assert.DoesNotContain("AssignedTo", handler.Requests.Single().Body);
    }

    [Fact]
    public async Task FetchWorkItems_BatchFailure_ReturnsEmpty()
    {
        var (client, _) = Create(request => request.RequestUri!.AbsolutePath.EndsWith("/wiql")
            ? Json("""{"workItems":[{"id":1}]}""")
            : Json("{}", HttpStatusCode.InternalServerError));

        var result = await client.FetchWorkItemsAsync(Connection(), ["a"], null);

        Assert.Empty(result);
    }

    [Fact]
    public async Task FetchWorkItems_ReadsTheParentTheEstimateAndTheDatesOfTheSprint()
    {
        const string items = """
        {"value":[
          {"id":21,"fields":{
            "System.Title":"Build the form","System.WorkItemType":"Task","System.State":"Closed","System.Parent":9,
            "System.IterationPath":"Fika\\Release 1\\Sprint 1",
            "Microsoft.VSTS.Scheduling.OriginalEstimate":6.5,
            "Microsoft.VSTS.Common.ActivatedDate":"2025-01-07T08:00:00Z",
            "Microsoft.VSTS.Common.ClosedDate":"2025-01-09T15:00:00Z"}},
          {"id":22,"fields":{"System.WorkItemType":"Task","System.State":"Active","System.IterationPath":"Fika\\Release 1",
            "Microsoft.VSTS.Common.ClosedDate":"2025-01-09T15:00:00Z"}}
        ]}
        """;
        const string iterations = """
        {"name":"Fika","children":[{"name":"Release 1","attributes":{"startDate":"2025-01-01T00:00:00Z","finishDate":"2025-03-31T00:00:00Z"},
          "children":[{"name":"Sprint 1","attributes":{"startDate":"2025-01-06T00:00:00Z","finishDate":"2025-01-17T00:00:00Z"}},{"name":"Later"}]}]}
        """;
        var (client, handler) = Create(incoming => incoming.RequestUri!.AbsolutePath switch
        {
            var path when path.EndsWith("/wiql") => Json("""{"workItems":[{"id":21},{"id":22}]}"""),
            var path when path.EndsWith("/Iterations") => Json(iterations),
            var path when path.EndsWith("/workitemsbatch") => Json(incoming.Content!.ReadAsStringAsync().Result.Contains("System.Title")
                ? items
                : """{"value":[{"id":9,"fields":{"System.WorkItemType":"User Story","System.State":"Resolved"}}]}"""),
            _ => Json("""{"value":null}""")
        });

        var result = await client.FetchWorkItemsAsync(Connection(), ["Anna"], null);

        var task = result.Single(item => item.ExternalId == "21");
        Assert.Equal(("AB#9", (WorkItemType?)WorkItemType.UserStory, "Resolved", (double?)6.5), (task.ParentKey, task.ParentType, task.ParentBoardState, task.EstimatedHours));
        Assert.NotNull(task.ParentStatus);
        Assert.Equal((new DateTime(2025, 1, 6), new DateTime(2025, 1, 17)), (task.IterationStart, task.IterationEnd));
        Assert.Equal((new DateTime(2025, 1, 7, 8, 0, 0), new DateTime(2025, 1, 9, 15, 0, 0)), (task.Timeline.PickedUpAtUtc, task.Timeline.CompletedAtUtc));

        var open = result.Single(item => item.ExternalId == "22");
        Assert.Equal((null, null, null, null), (open.ParentKey, open.ParentType, open.IterationStart, open.Timeline.CompletedAtUtc));

        // Titles of parents can be about work of another team.
        Assert.DoesNotContain("System.Title", handler.Requests.Single(request => request.Body?.Contains("[9]") == true).Body);
    }

    [Fact]
    public async Task FetchWorkItems_MapsFieldsAndTimeline()
    {
        const string batch = """
        {"value":[
          {"id":11,"fields":{
            "System.Title":"Fix login token=abc",
            "System.WorkItemType":"Bug",
            "System.State":"Active",
            "System.AssignedTo":{"displayName":"Anna"},
            "System.IterationPath":"Fika\\Sprint 1",
            "System.CreatedDate":"2025-01-02T03:04:05Z",
            "Microsoft.VSTS.Common.Priority":1,
            "Microsoft.VSTS.Scheduling.StoryPoints":2.6}},
          {"id":12,"fields":{"System.WorkItemType":"User Story","Microsoft.VSTS.Common.Priority":2}},
          {"id":13,"fields":{"System.WorkItemType":"Task","Microsoft.VSTS.Common.Priority":3}},
          {"id":14,"fields":{"System.WorkItemType":"Epic","Microsoft.VSTS.Common.Priority":4,"System.AssignedTo":"plain"}},
          {"id":15,"fields":{"System.WorkItemType":"Product Backlog Item","Microsoft.VSTS.Common.Priority":9}},
          {"id":16,"fields":{"System.WorkItemType":"Requirement"}},
          {"id":17}
        ]}
        """;
        const string updates = """
        {"value":[
          {"fields":{"System.State":{"newValue":"New"},"System.ChangedDate":{"newValue":"2025-01-02T00:00:00Z"}}},
          {"fields":{"System.State":{"newValue":"Active"}},"revisedDate":"2025-01-03T00:00:00Z"},
          {"fields":{"System.State":{"oldValue":"Active"}}},
          {"fields":{"System.State":{"newValue":"Closed"}}},
          {"fields":{"System.Title":{"newValue":"x"}}},
          {}
        ]}
        """;

        var (client, handler) = Create(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/wiql")) return Json("""{"workItems":[{"id":11},{"id":12},{"id":13},{"id":14},{"id":15},{"id":16}]}""");
            if (path.EndsWith("/workitemsbatch")) return Json(batch);
            if (path.EndsWith("/11/updates")) return Json(updates);
            if (path.EndsWith("/12/updates")) return Json("{}", HttpStatusCode.NotFound);
            if (path.EndsWith("/13/updates")) throw new HttpRequestException("history down");
            return Json("""{"value":null}""");
        });

        var result = await client.FetchWorkItemsAsync(
            Connection(policy: ContentSensitivityPolicy.RedactedTitles), ["Anna"], null);

        Assert.Equal(6, result.Count);
        var bug = result.Single(importedItem => importedItem.ExternalId == "11");
        Assert.Equal("AB#11", bug.Key);
        Assert.StartsWith("AB#11 Fix login", bug.Title);
        Assert.DoesNotContain("abc", bug.Title);
        Assert.Equal(string.Empty, bug.Description);
        Assert.Equal($"{Org}/O%27Project/_workitems/edit/11", bug.ExternalUrl);
        Assert.Equal(WorkItemType.Bug, bug.Type);
        Assert.Equal(PriorityLevel.Critical, bug.Priority);
        Assert.Equal(3, bug.StoryPoints);
        Assert.Equal("Anna", bug.AssignedToDisplayName);
        Assert.Equal("Fika\\Sprint 1", bug.IterationPath);
        Assert.Equal("Active", bug.BoardState);
        Assert.Equal(new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc), bug.CreatedAtUtc);
        Assert.NotNull(bug.Timeline);

        var story = result.Single(importedItem => importedItem.ExternalId == "12");
        Assert.Equal(WorkItemType.UserStory, story.Type);
        Assert.Equal(PriorityLevel.High, story.Priority);
        Assert.Equal("AB#12", story.Title);
        Assert.Equal(WorkItemStatus.Backlog, story.Status);
        Assert.Null(story.AssignedToDisplayName);

        Assert.Equal(WorkItemType.TaskPbi, result.Single(importedItem => importedItem.ExternalId == "13").Type);
        Assert.Equal(PriorityLevel.Medium, result.Single(importedItem => importedItem.ExternalId == "13").Priority);
        Assert.Equal(WorkItemType.TaskPbi, result.Single(importedItem => importedItem.ExternalId == "14").Type);
        Assert.Equal(PriorityLevel.Low, result.Single(importedItem => importedItem.ExternalId == "14").Priority);
        Assert.Null(result.Single(importedItem => importedItem.ExternalId == "14").AssignedToDisplayName);
        Assert.Equal(WorkItemType.UserStory, result.Single(importedItem => importedItem.ExternalId == "15").Type);
        Assert.Equal(PriorityLevel.Medium, result.Single(importedItem => importedItem.ExternalId == "15").Priority);
        Assert.Equal(WorkItemType.UserStory, result.Single(importedItem => importedItem.ExternalId == "16").Type);

        Assert.DoesNotContain(handler.Requests, request => request.Body?.Contains("System.Description") == true);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    public async Task EmptyReplies_ImportNothing(string body)
    {
        var (client, _) = Create(_ => Json(body));
        Assert.Empty(await client.FetchWorkItemsAsync(Connection(), ["Anna"], null));
        Assert.Empty(await client.FetchPullRequestsAsync(Connection(), []));

        (client, _) = Create(request => request.RequestUri!.AbsolutePath.EndsWith("/wiql", StringComparison.Ordinal) ? Json("""{"workItems":[{"id":1}]}""") : Json(body));
        Assert.Empty(await client.FetchWorkItemsAsync(Connection(), ["Anna"], null));

        (client, _) = Create(request => request.RequestUri!.AbsolutePath switch
        {
            var path when path.EndsWith("/repositories", StringComparison.Ordinal) => Json("""{"value":[{"id":"r1"},{"id":"r2"}]}"""),
            var path when path.EndsWith("/r1/pullrequests", StringComparison.Ordinal) => Json("""{"value":[{"pullRequestId":5}]}"""),
            _ => Json(body)
        });
        var bare = Assert.Single(await client.FetchPullRequestsAsync(Connection(), []));
        Assert.Equal(("Pull Request #5", string.Empty, "active", null, null), (bare.Title, bare.Url, bare.Status, bare.AuthorIdentity, bare.ReviewerIdentity));
        Assert.Empty(await client.FetchPullRequestsAsync(Connection(), ["Anna"]));
    }

    [Fact]
    public async Task FetchWorkItems_MetricsOnlyPolicy_KeepsReferenceOnly()
    {
        var (client, _) = Create(request => request.RequestUri!.AbsolutePath switch
        {
            var part when part.EndsWith("/wiql") => Json("""{"workItems":[{"id":5}]}"""),
            var part when part.EndsWith("/workitemsbatch") => Json("""{"value":[{"id":5,"fields":{"System.Title":"Secret client words"}}]}"""),
            _ => Json("""{"value":[]}""")
        });

        var item = Assert.Single(await client.FetchWorkItemsAsync(Connection(), ["a"], null));

        Assert.Equal("AB#5", item.Title);
    }

    [Fact]
    public async Task FetchWorkItems_HistoryBudget_IsCappedAt150Lookups()
    {
        var ids = string.Join(",", Enumerable.Range(1, 210).Select(number => $"{{\"id\":{number}}}"));
        var (client, handler) = Create(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/wiql")) return Json($"{{\"workItems\":[{ids}]}}");
            if (path.EndsWith("/workitemsbatch"))
            {
                var body = request.Content!.ReadAsStringAsync().Result;
                var batchIds = System.Text.Json.JsonElement.Parse(body).GetProperty("ids")
                    .EnumerateArray().Select(element => element.GetInt32());
                return Json("{\"value\":[" + string.Join(",", batchIds.Select(number => $"{{\"id\":{number},\"fields\":{{}}}}")) + "]}");
            }
            return Json("""{"value":[]}""");
        });

        var result = await client.FetchWorkItemsAsync(Connection(), ["a"], null);

        Assert.Equal(210, result.Count);
        Assert.Equal(2, handler.Requests.Count(request => request.Url.Contains("workitemsbatch")));
        Assert.Equal(150, handler.Requests.Count(request => request.Url.Contains("/updates")));
    }

    private sealed record RecordedRequest(string Url, string? AuthScheme, string? AuthParameter, string? Body);

    private sealed class RoutingHandler(Func<HttpRequestMessage, HttpResponseMessage> route) : HttpMessageHandler
    {
        public List<RecordedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new RecordedRequest(
                request.RequestUri!.ToString(),
                request.Headers.Authorization?.Scheme,
                request.Headers.Authorization?.Parameter,
                body));

            if (body is not null)
            {
                request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            }

            return route(request);
        }
    }

    private sealed class PrefixProtector : ICredentialProtector
    {
        public string Protect(string plainTextCredential) => "enc:" + plainTextCredential;

        public string? Unprotect(string encryptedCredential) =>
            encryptedCredential.StartsWith("enc:") ? encryptedCredential[4..] : null;
    }
}
