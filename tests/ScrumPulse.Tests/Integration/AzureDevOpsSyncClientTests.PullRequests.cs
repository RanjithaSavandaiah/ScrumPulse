namespace ScrumPulse.Tests.Integration;

using System.Net;
using ScrumPulse.Domain.Enums;
using Xunit;

public partial class AzureDevOpsSyncClientTests
{
    [Fact]
    public async Task FetchPullRequests_WithoutCredential_ReturnsEmpty()
    {
        var (client, handler) = Create(_ => Json("{}"));

        Assert.Empty(await client.FetchPullRequestsAsync(Connection(credential: null), []));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task FetchPullRequests_RepositoryQueryFails_ReturnsEmpty()
    {
        var (client, _) = Create(_ => Json("{}", HttpStatusCode.Unauthorized));

        Assert.Empty(await client.FetchPullRequestsAsync(Connection(), []));
    }

    [Fact]
    public async Task FetchPullRequests_NoRepositories_ReturnsEmpty()
    {
        var (client, handler) = Create(_ => Json("""{"value":[]}"""));

        Assert.Empty(await client.FetchPullRequestsAsync(Connection(), []));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task FetchPullRequests_MapsRosterPullRequestsAndComments()
    {
        const string pullRequests = """
        {"value":[
          {"pullRequestId":1,"title":"Add login","status":"completed","url":"u1",
           "creationDate":"2025-02-01T10:00:00Z","closedDate":"2025-02-02T10:00:00Z",
           "createdBy":{"displayName":"Anna","uniqueName":"anna@fika.se"},
           "reviewers":[{"displayName":"Erik","uniqueName":"erik@fika.se","vote":10}]},
          {"pullRequestId":2,"createdBy":{"displayName":"Outsider","uniqueName":"x@client.com"}},
          {"pullRequestId":3,"creationDate":"2025-02-03T10:00:00Z","createdBy":{"displayName":"Erik"}}
        ]}
        """;
        const string threads = """
        {"value":[
          {"id":1,"comments":[
            {"id":1,"content":"Please add null check here","commentType":"text","author":{"uniqueName":"erik@fika.se"}},
            {"id":2,"content":"Please add null check here too","commentType":"text","author":{"displayName":"Client Person"}},
            {"id":3,"content":"Voted 10","commentType":"system"},
            {"id":4,"content":"  ","commentType":"text"}
          ]},
          {"id":2}
        ]}
        """;

        var (client, _) = Create(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/repositories")) return Json("""{"value":[{"id":"r1","name":"api"},{"id":"r2","name":"broken"}]}""");
            if (path.EndsWith("/r1/pullrequests")) return Json(pullRequests);
            if (path.EndsWith("/r2/pullrequests")) return Json("{}", HttpStatusCode.NotFound);
            if (path.EndsWith("/1/threads")) return Json(threads);
            if (path.EndsWith("/3/threads")) return Json("{}", HttpStatusCode.Forbidden);
            return Json("{}");
        });

        var result = await client.FetchPullRequestsAsync(Connection(), ["anna@fika.se", "Erik", "erik@fika.se"]);

        Assert.Equal(2, result.Count);
        var first = result.Single(pullRequest => pullRequest.ExternalPrId == "1");
        Assert.Equal("#1", first.PrNumber);
        Assert.Equal("Add login", first.Title);
        Assert.Equal("u1", first.Url);
        Assert.Equal("anna@fika.se", first.AuthorIdentity);
        Assert.Equal("Anna", first.AuthorDisplayName);
        Assert.Equal("erik@fika.se", first.ReviewerIdentity);
        Assert.Equal("Erik", first.ReviewerDisplayName);
        Assert.Equal("completed", first.Status);
        Assert.NotNull(first.ClosedAtUtc);
        Assert.Equal(2, first.Comments.Count);
        Assert.True(first.Comments[0].IsFromRosterMember);
        Assert.False(first.Comments[1].IsFromRosterMember);
        Assert.Equal(2, first.TotalCommentsCount);
        Assert.False(string.IsNullOrWhiteSpace(first.ReviewSummary));

        var third = result.Single(pullRequest => pullRequest.ExternalPrId == "3");
        Assert.Equal("Pull Request #3", third.Title);
        Assert.Equal(string.Empty, third.Url);
        Assert.Equal("active", third.Status);
        Assert.Null(third.ReviewerIdentity);
        Assert.Empty(third.Comments);
        Assert.Equal("No review comments recorded", third.ReviewSummary);
    }

    [Fact]
    public async Task FetchPullRequests_ThreadFailureAndEmptyRoster_StillImports()
    {
        var (client, _) = Create(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/repositories")) return Json("""{"value":[{"id":"r1"}]}""");
            if (path.EndsWith("/pullrequests")) return Json("""{"value":[{"pullRequestId":7,"createdBy":{"displayName":"Anyone"}}]}""");
            throw new HttpRequestException("threads down");
        });

        var pullRequest = Assert.Single(await client.FetchPullRequestsAsync(Connection(), []));

        Assert.Empty(pullRequest.Comments);
    }

    [Fact]
    public async Task FetchPullRequests_EmptyRosterComments_CountAsRoster_AndThemesSummarised()
    {
        var (client, _) = Create(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/repositories")) return Json("""{"value":[{"id":"r1"}]}""");
            if (path.EndsWith("/pullrequests")) return Json("""{"value":[{"pullRequestId":8}]}""");
            return Json("""{"value":[{"comments":[{"content":"Looks good, nice work","commentType":"text"}]}]}""");
        });

        var pullRequest = Assert.Single(await client.FetchPullRequestsAsync(
            Connection(filter: BoardAssigneeFilter.EveryoneInAreaPath), []));

        Assert.True(Assert.Single(pullRequest.Comments).IsFromRosterMember);
        Assert.False(string.IsNullOrWhiteSpace(pullRequest.ReviewSummary));
    }

    [Fact]
    public async Task FetchPullRequests_ThreadBudget_IsCappedAt30()
    {
        var prList = "{\"value\":[" + string.Join(",", Enumerable.Range(1, 20).Select(number => $"{{\"pullRequestId\":{number}}}")) + "]}";
        var (client, handler) = Create(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/repositories"))
                return Json("{\"value\":[" + string.Join(",", Enumerable.Range(1, 7).Select(number => $"{{\"id\":\"r{number}\"}}")) + "]}");
            if (path.EndsWith("/pullrequests")) return Json(prList);
            return Json("""{"value":null}""");
        });

        var result = await client.FetchPullRequestsAsync(Connection(filter: BoardAssigneeFilter.EveryoneInAreaPath), []);

        Assert.Equal(140, result.Count);
        Assert.Equal(7, handler.Requests.Count(request => request.Url.Contains("/pullrequests?")));
        Assert.Equal(30, handler.Requests.Count(request => request.Url.Contains("/threads")));
    }

    [Fact]
    public async Task FetchPullRequests_ReadsPagesUntilTheLastOne()
    {
        var (client, handler) = Create(incoming =>
        {
            if (incoming.RequestUri!.AbsolutePath.EndsWith("/repositories")) return Json("""{"value":[{"id":"r1"}]}""");
            if (!incoming.RequestUri.AbsolutePath.EndsWith("/pullrequests")) return Json("""{"value":null}""");

            var count = incoming.RequestUri.Query.Contains("$skip=0") ? 100 : 3;
            var offset = count == 100 ? 0 : 100;
            return Json("{\"value\":[" + string.Join(",", Enumerable.Range(offset, count).Select(number => $"{{\"pullRequestId\":{number}}}")) + "]}");
        });

        var result = await client.FetchPullRequestsAsync(Connection(filter: BoardAssigneeFilter.EveryoneInAreaPath), []);

        Assert.Equal(103, result.Count);
        Assert.Equal(2, handler.Requests.Count(request => request.Url.Contains("/pullrequests?")));
    }
}
