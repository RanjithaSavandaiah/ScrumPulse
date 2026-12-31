namespace ScrumPulse.Tests.Api;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using Xunit;

/// <summary>Pull request logs, board connection, file imports, reports and the AI endpoints over HTTP.</summary>
public class ReportingApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static Task<HttpResponseMessage> Post(HttpClient client, string url, object body) =>
        client.PostAsJsonAsync(url, body, ApiFactory.Json);

    private static MultipartFormDataContent FileUpload(string content, string fileName = "export.csv", string contentType = "application/octet-stream", string field = "file")
    {
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(content));
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { file, field, fileName } };
    }

    // Pull requests

    private const string PullRequestCsv = """
        PR Number,Title,Author,Reviewer,Total Comments,Actionable Comments,Status
        #101,Add caching,anna@example.com,bob@example.com,12,5,Merged
        """;

    [Fact]
    public async Task PullRequest_CanBeLoggedMeasuredAndDeleted()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var bob = await squad.AddMemberAsync("Bob");
        var sprint = await squad.AddSprintAsync();
        var item = new WorkItem { Title = "Login page" };
        await squad.SaveAsync(item);

        var response = await Post(squad.Member, "/api/pullrequests", new CreatePullRequestLogRequest(
            item.Id, anna.Id, bob.Id, sprint.Id, "#7", "Login", "https://example.com/pr/7", 4, 9, "Tidy", "merged"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var log = await response.ReadAsync<PullRequestLogDto>();
        Assert.Equal(("Anna", "Bob", "Sprint 1", "Login page", 4), (log.AuthorName, log.ReviewerName, log.SprintName, log.WorkItemTitle, log.ActionableCommentsCount));
        Assert.NotNull(log.MergedAtUtc);

        var minimal = await (await Post(squad.Member, "/api/pullrequests", new CreatePullRequestLogRequest(
            null, anna.Id, null, null, "#8", "Fix", "https://example.com/pr/8", -3, 2, "", "unknown status"))).ReadAsync<PullRequestLogDto>();
        Assert.Equal((0, 0, "Approved", (DateTime?)null), (minimal.TotalCommentsCount, minimal.ActionableCommentsCount, minimal.ReviewStatus, minimal.MergedAtUtc));

        Assert.Equal("#7", Assert.Single(await squad.Member.GetAsync<List<PullRequestLogDto>>($"/api/pullrequests?sprintId={sprint.Id}")).PrNumber);
        var metrics = await squad.Member.GetAsync<List<DeveloperPrMetricsDto>>("/api/pullrequests/developer-metrics");
        Assert.Equal((2, 100d), metrics.Where(metric => metric.DeveloperId == anna.Id).Select(metric => (metric.TotalPrsCreated, metric.ActionabilityRatePercentage)).Single());
        Assert.Equal((0, 0d), metrics.Where(metric => metric.DeveloperId == bob.Id).Select(metric => (metric.TotalPrsCreated, metric.AvgCommentsPerPr)).Single());

        Assert.Equal(HttpStatusCode.NoContent, (await squad.Lead.DeleteAsync($"/api/pullrequests/{log.Id}")).StatusCode);
        Assert.Single(await squad.Member.GetAsync<List<PullRequestLogDto>>("/api/pull-requests"));
    }

    [Fact]
    public async Task PullRequests_CanBeImportedFromAFileOrPastedText()
    {
        var squad = await factory.CreateSquadAsync();
        await squad.AddMemberAsync();
        await squad.AddMemberAsync("Bob");

        var imported = await (await squad.Lead.PostAsync("/api/pullrequests/import", FileUpload(PullRequestCsv))).ReadAsync<PullRequestSyncResultDto>();
        var again = await (await Post(squad.Lead, "/api/pullrequests/import-text", new ImportPrCsvRequest(PullRequestCsv))).ReadAsync<PullRequestSyncResultDto>();

        Assert.Equal((1, 0), (imported.CreatedCount, imported.UpdatedCount));
        Assert.Equal((0, 1), (again.CreatedCount, again.UpdatedCount));
        Assert.Equal(HttpStatusCode.OK, (await squad.Lead.PostAsync("/api/pullrequests/import", FileUpload(PullRequestCsv, "export", "text/csv"))).StatusCode);
    }

    [Fact]
    public async Task PullRequestImport_RejectsUnusableInput()
    {
        var squad = await factory.CreateSquadAsync();
        const string url = "/api/pullrequests/import";

        Assert.Equal(HttpStatusCode.BadRequest, (await squad.Lead.PostAsync(url, FileUpload("x", "notes.txt"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await squad.Lead.PostAsync(url, FileUpload(string.Empty))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await squad.Lead.PostAsync(url, FileUpload("x", field: "other"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(squad.Lead, "/api/pullrequests/import-text", new ImportPrCsvRequest(" "))).StatusCode);
    }

    [Theory]
    [InlineData("/api/pullrequests/sync")]
    [InlineData("/api/board-connections/sync")]
    public async Task Sync_ExplainsWhenNoBoardIsConnected(string url)
    {
        var squad = await factory.CreateSquadAsync();

        var response = await squad.Lead.PostAsync(url, null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("No board connected", (await response.ReadAsync<ProblemDetails>()).Title);
    }

    // Board connection

    [Fact]
    public async Task BoardConnection_CanBeSavedAndRemovedWithoutRevealingItsToken()
    {
        var squad = await factory.CreateSquadAsync();
        const string url = "/api/board-connections";
        Assert.Equal(HttpStatusCode.NoContent, (await squad.Lead.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await squad.Lead.DeleteAsync(url)).StatusCode);

        var saved = await squad.Lead.PutAsJsonAsync(url, new SaveBoardConnectionRequest("https://contoso.visualstudio.com/", " Project ", " Area ", "secret-token"), ApiFactory.Json);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        var other = await factory.CreateSquadAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await other.Lead.GetAsync(url)).StatusCode);

        await squad.WithDatabaseAsync(async dbContext =>
        {
            Assert.Single(dbContext.BoardConnections.ToList()).IsEnabled = false;
            await dbContext.SaveChangesAsync();
        });
        Assert.Contains("turned off", await (await squad.Lead.PostAsync("/api/pullrequests/sync", null)).Content.ReadAsStringAsync());

        // A different query avoids the cached "nothing connected" answer.
        var body = await squad.Lead.GetStringAsync($"{url}?fresh=1");
        Assert.Contains("https://contoso.visualstudio.com", body);
        Assert.DoesNotContain("secret-token", body);

        Assert.Equal(HttpStatusCode.NoContent, (await squad.Lead.DeleteAsync(url)).StatusCode);
        Assert.NotEmpty((await squad.Lead.GetAsync<BoardStateMappingDefaultsDto>($"{url}/state-mapping-defaults")).AzureDevOpsDefaults);
    }

    [Theory]
    [InlineData("http://dev.azure.com/contoso")]
    [InlineData("https://dev.azure.com.attacker.example/contoso")]
    [InlineData("https://localhost/contoso")]
    [InlineData("not a url at all")]
    public async Task BoardConnection_OnlyAcceptsAzureDevOpsAddresses(string organisationUrl)
    {
        var squad = await factory.CreateSquadAsync();

        var response = await squad.Lead.PutAsJsonAsync("/api/board-connections", new SaveBoardConnectionRequest(organisationUrl, "Project", null, "token"), ApiFactory.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task BoardConnection_NeedsAProjectName()
    {
        var squad = await factory.CreateSquadAsync();

        var response = await squad.Lead.PutAsJsonAsync("/api/board-connections", new SaveBoardConnectionRequest("https://dev.azure.com/contoso", "", null, "long-enough-token"), ApiFactory.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task BoardExport_CanBeImportedFromAFile()
    {
        var squad = await factory.CreateSquadAsync();
        const string url = "/api/board-connections/import";
        await squad.AddMemberAsync();

        var response = await squad.Lead.PostAsync(url, FileUpload("ID,Title,State,Assigned To\n42,Login,Active,Anna <anna@example.com>\n"));

        Assert.Equal(1, (await response.ReadAsync<BoardSyncResultDto>()).ImportedCount);
        Assert.Equal(HttpStatusCode.BadRequest, (await squad.Lead.PostAsync(url, FileUpload("x", "notes.txt"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await squad.Lead.PostAsync(url, FileUpload(string.Empty))).StatusCode);
    }

    // Reports

    [Fact]
    public async Task SprintReports_ReflectWhatWasDelivered()
    {
        var squad = await factory.CreateSquadAsync();
        var previous = await squad.AddSprintAsync("Previous", active: false);
        var current = await squad.AddSprintAsync("Current");
        await squad.SaveAsync(
            new WorkItem { Title = "Old", SprintId = previous.Id, StoryPoints = 5, Status = WorkItemStatus.Done },
            new WorkItem
            {
                Title = "New",
                SprintId = current.Id,
                StoryPoints = 10,
                Status = WorkItemStatus.Done,
                PickedUpAtUtc = DateTime.UtcNow,
                PrCreatedAtUtc = DateTime.UtcNow,
                PrApprovedAtUtc = DateTime.UtcNow,
                PrMergedAtUtc = DateTime.UtcNow,
                QaStartedAtUtc = DateTime.UtcNow,
                CompletedAtUtc = DateTime.UtcNow
            });

        var report = await squad.Member.GetAsync<ExecutiveReportDto>($"/api/executive-reports/sprint/{current.Id}");
        Assert.Equal((10, 50), (report.DeliveredPoints, report.SayDoRatioPercentage));

        var comparison = await squad.Member.GetAsync<SprintComparisonDto>($"/api/executive-reports/compare?sprintA={previous.Id}&sprintB={current.Id}");
        Assert.Equal(5, comparison.Metrics.Single(metric => metric.MetricName == "Delivered Story Points").Delta);

        Assert.Equal(2, (await squad.Member.GetAsync<SprintVelocityTrendDto>("/api/executive-reports/velocity-trend")).Sprints.Count);
        Assert.Equal("Current", (await squad.Member.GetAsync<SprintHealthDto>($"/api/executive-reports/sprint/{current.Id}/health")).SprintName);
        Assert.Contains("New", await squad.Member.GetStringAsync($"/api/executive-reports/sprint/{current.Id}/export-csv"));
    }

    [Fact]
    public async Task SprintReports_CannotReachAnotherSquad()
    {
        var squad = await factory.CreateSquadAsync();
        var other = await factory.CreateSquadAsync();
        var sprint = await other.AddSprintAsync("Secret sprint");
        await other.SaveAsync(new WorkItem { Title = "Secret item", SprintId = sprint.Id, StoryPoints = 5 });

        Assert.Equal(HttpStatusCode.NotFound, (await squad.Lead.GetAsync($"/api/executive-reports/compare?sprintA={sprint.Id}&sprintB={sprint.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await squad.Lead.GetAsync($"/api/executive-reports/sprint/{sprint.Id}/export-csv")).StatusCode);
        Assert.DoesNotContain("Secret", await squad.Lead.GetStringAsync("/api/executive-reports/export-json"));
        Assert.DoesNotContain("Secret", await squad.Lead.GetStringAsync($"/api/executive-reports/sprint/{sprint.Id}"));
    }

    [Fact]
    public async Task TeamPerformance_CoversRecentSprints()
    {
        var squad = await factory.CreateSquadAsync();
        var sprint = await squad.AddSprintAsync();
        await squad.SaveAsync(new WorkItem { Title = "Done", SprintId = sprint.Id, StoryPoints = 10, Status = WorkItemStatus.Done });

        var summary = await squad.Member.GetAsync<TeamPerformanceSummaryDto>("/api/team-performance/summary");
        Assert.Equal(("N/A", 0), (summary.PerformanceGrade, summary.SprintsAnalyzed));
        Assert.Contains("still running", summary.Headline);
        Assert.Equal(10, Assert.Single(await squad.Member.GetAsync<List<SprintGrowthSnapshotDto>>("/api/team-performance/growth-trend")).DeliveredPoints);
        Assert.Equal(HttpStatusCode.OK, (await squad.Member.GetAsync("/api/team-performance/highlights")).StatusCode);
    }

    [Fact]
    public async Task DeveloperReport_IsOnlyForAScrumMasterAndOnlyAboutTheirSquad()
    {
        var squad = await factory.CreateSquadAsync();
        var other = await factory.CreateSquadAsync();
        var sprint = await squad.AddSprintAsync("Ours");
        var theirs = await other.AddSprintAsync("Theirs");
        var anna = await squad.AddMemberAsync();
        await squad.SaveAsync(new WorkItem { Title = "Login", Key = "SP-1", SprintId = sprint.Id, AssigneeId = anna.Id, Status = WorkItemStatus.Done });

        Assert.Equal(HttpStatusCode.Forbidden, (await squad.Member.GetAsync("/api/developer-report")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await squad.Lead.GetAsync($"/api/developer-report?fromSprintId={theirs.Id}")).StatusCode);

        var report = await squad.Lead.GetAsync<DeveloperReportDto>($"/api/developer-report?fromSprintId={sprint.Id}&toSprintId={sprint.Id}");

        Assert.Equal("Ours", Assert.Single(report.Sprints).Name);
        Assert.Equal(1, report.Developers.Single(developer => developer.MemberId == anna.Id).Finished.Value);
    }

    [Fact]
    public async Task Overview_IsForTheWholeSquad()
    {
        var squad = await factory.CreateSquadAsync();

        await squad.AddSprintAsync();

        Assert.Equal(1, (await squad.Member.GetAsync<OverviewDto>("/api/overview")).SprintsChecked);
    }

    // AI endpoints, with no provider configured

    [Fact]
    public async Task CoachInsights_StillWorkWithoutAProvider()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var sprint = await squad.AddSprintAsync();

        foreach (var path in new[] { $"individual/{anna.Id}", $"project/{sprint.Id}", "company" })
        {
            Assert.Equal(HttpStatusCode.OK, (await squad.Lead.GetAsync($"/api/aicoach/{path}")).StatusCode);
        }

        foreach (var request in new GenerateAiSuggestionsRequest[] { new("Individual", anna.Id), new("Project", SprintId: sprint.Id), new("Individual"), new("Project"), new() })
        {
            Assert.Equal(HttpStatusCode.OK, (await Post(squad.Lead, "/api/aicoach/suggest", request)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await Post(squad.Member, "/api/aicoach/suggest", new GenerateAiSuggestionsRequest("Individual", anna.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post(squad.Member, "/api/aicoach/chat", new CopilotChatRequest("How is the sprint going?"))).StatusCode);
    }

    [Fact]
    public async Task VoiceStandup_ExplainsWhenNoSpeechProviderIsConfigured()
    {
        var squad = await factory.CreateSquadAsync();
        await squad.AddMemberAsync();
        const string transcript = "Anna: yesterday I finished the login page. Today I will write the tests for it.";

        Assert.Equal(HttpStatusCode.OK, (await squad.Lead.GetAsync("/api/standup-scribe/status")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await squad.Lead.PostAsync("/api/standup-scribe/transcribe", FileUpload(string.Empty, "a.webm", field: "audio"))).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await squad.Lead.PostAsync("/api/standup-scribe/transcribe", FileUpload("sound", "a.webm", field: "audio"))).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Post(squad.Lead, "/api/standup-scribe/draft", new { transcript })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(squad.Lead, "/api/standup-scribe/draft", new { transcript = "too short" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(squad.Lead, "/api/standup-scribe/draft", new { transcript = new string('a', 14_001) })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(squad.Member, "/api/standup-scribe/draft", new { transcript })).StatusCode);
    }

    [Fact]
    public async Task VoiceStandup_SavesWhatWasReviewed_AndUpdatesItTheSameDay()
    {
        var squad = await factory.CreateSquadAsync();
        var (anna, bob) = (await squad.AddMemberAsync(), await squad.AddMemberAsync("Bob"));
        var sprint = await squad.AddSprintAsync();

        // Typed by Bob himself, so the voice standup must leave it alone.
        await Post(squad.Lead, "/api/standups", new SubmitStandupRequest(bob.Id, "Typed", "Typed", null, 5, null));

        await Save(new([new(anna.Id, " Login page ", "Tests", " "), new(bob.Id, BlockersText: "VPN")], sprint.Id));
        await Save(new([new(anna.Id, "Login page and logout")]));

        await squad.WithDatabaseAsync(async dbContext =>
        {
            var saved = await dbContext.DailyStandups.OrderBy(standup => standup.YesterdaySummary).ToListAsync();
            Assert.Equal(
                [(bob.Id, "", "VPN", 0), (anna.Id, "Login page and logout", null, 0), (bob.Id, "Typed", "None", 5)],
                saved.Select(standup => (standup.TeamMemberId, standup.YesterdaySummary, standup.BlockersText, standup.MoodScore)));
            Assert.Equal((sprint.Id, "AI scribe (checked by ScrumMaster user)"), (saved[1].SprintId!.Value, saved[1].CreatedBy));
        });

        async Task Save(SaveReviewedStandupsRequest request) =>
            Assert.Equal(HttpStatusCode.OK, (await Post(squad.Lead, "/api/standup-scribe/save", request)).StatusCode);
    }

    [Fact]
    public async Task VoiceStandup_RefusesUpdatesThatCannotBeRight()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();
        var stranger = await (await factory.CreateSquadAsync()).AddMemberAsync("Stranger");
        ReviewedStandup update = new(anna.Id, "Login page");

        foreach (var request in new SaveReviewedStandupsRequest[]
        {
            new([]),
            new([update, update]),
            new([new(anna.Id, " ")]),
            new([new(stranger.Id, "Hello")]),
            new([update], Guid.NewGuid()),
            new([new(anna.Id, new string('a', 1001))])
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await Post(squad.Lead, "/api/standup-scribe/save", request)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await Post(squad.Member, "/api/standup-scribe/save", new SaveReviewedStandupsRequest([update]))).StatusCode);
        await squad.WithDatabaseAsync(async dbContext => Assert.Empty(await dbContext.DailyStandups.ToListAsync()));
    }
}
