namespace ScrumPulse.Tests.Api;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Api.Controllers;
using ScrumPulse.Api.Middleware;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Enums;
using Xunit;

public sealed class DemoApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly DateTime Today = DateTime.UtcNow.Date;

    private async Task<HttpClient> StartDemoAsync()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var demo = await client.PostAsync("/api/demo", null);
        var started = await demo.Content.ReadFromJsonAsync<DemoStartedResponse>(ApiFactory.Json);
        client.DefaultRequestHeaders.Add(DemoMiddleware.Header, started!.Id);
        return client;
    }

    private static async Task<JsonElement> Get(HttpClient demo, string path)
    {
        var response = await demo.GetAsync(path);
        Assert.True(response.IsSuccessStatusCode, $"{path} answered {(int)response.StatusCode}");
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement> Send(HttpClient demo, HttpMethod method, string path, object? body = null, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var response = await demo.SendAsync(new HttpRequestMessage(method, path) { Content = JsonContent.Create(body ?? new { }, options: ApiFactory.Json) });
        Assert.Equal(expected, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        return text.Length == 0 ? default : JsonSerializer.Deserialize<JsonElement>(text);
    }

    private static string[] Texts(JsonElement list, string property) => [.. list.EnumerateArray().Select(item => item.GetProperty(property).GetString()!)];

    [Fact]
    public async Task EveryScreen_HasSomethingToShow()
    {
        var demo = await StartDemoAsync();
        var sprint = (await Get(demo, "/api/sprints")).EnumerateArray().Single(item => item.GetProperty("isActive").GetBoolean()).GetProperty("id").GetString();

        foreach (var path in new[]
        {
            "teams", "teammembers?all=true", "sprints", "workitems", "standups", "blockers", "leaves", "pullrequests", "pullrequests/developer-metrics",
            "feedback", "retrospectives/cards", "retrospectives/actions", "kudos", "techhub/tech-debt", "techhub/tech-talks",
            "team-performance/highlights", "team-performance/growth-trend"
        })
        {
            Assert.True((await Get(demo, $"/api/{path}")).GetArrayLength() > 0, $"{path} is empty");
        }

        Assert.True((await Get(demo, "/api/overview")).GetProperty("patterns").GetArrayLength() >= 3);
        Assert.True((await Get(demo, "/api/developer-report")).GetProperty("developers").GetArrayLength() == 4);
        Assert.True((await Get(demo, $"/api/leaves/capacity/{sprint}")).GetProperty("recommendedStoryPoints").GetInt32() > 0);
        Assert.InRange((await Get(demo, $"/api/executive-reports/sprint/{sprint}/health")).GetProperty("overallScore").GetInt32(), 1, 99);
        Assert.NotEqual("N/A", (await Get(demo, "/api/team-performance/summary")).GetProperty("performanceGrade").GetString());
        Assert.Equal("Checkout", (await Get(demo, "/api/board-connections")).GetProperty("teamOrAreaPath").GetString()!.Split('\\')[1]);
        Assert.False((await Get(demo, "/api/aicoach/company")).GetProperty("wasModelGenerated").GetBoolean());
    }

    [Fact]
    public async Task Changes_AreKeptInOneDemo_AndReachNobodyElse()
    {
        var (mine, other) = (await StartDemoAsync(), await StartDemoAsync());
        var member = (await Get(mine, "/api/teammembers")).EnumerateArray().First().GetProperty("id").GetGuid();

        await Send(mine, HttpMethod.Post, "/api/standups", new SubmitStandupRequest(member, "Only in my demo", "Nothing", null, 4, null));

        Assert.Contains("Only in my demo", Texts(await Get(mine, "/api/standups"), "yesterdaySummary"));
        Assert.DoesNotContain("Only in my demo", Texts(await Get(other, "/api/standups"), "yesterdaySummary"));
        await factory.WithDatabaseAsync(null, async dbContext =>
        {
            Assert.False(await dbContext.DailyStandups.IgnoreQueryFilters().AnyAsync(standup => standup.YesterdaySummary == "Only in my demo"));
            Assert.False(await dbContext.Teams.AnyAsync(team => team.Name == "Checkout Squad"));
        });
    }

    [Fact]
    public async Task ADemo_CannotOpenARealSquad_OrChangeTheRealSession()
    {
        var real = await factory.CreateSquadAsync();
        var demo = await StartDemoAsync();

        // Even with the cookie of a real Scrum Master next to it.
        demo.DefaultRequestHeaders.Add("Cookie", real.Lead.DefaultRequestHeaders.GetValues("Cookie"));

        Assert.Equal(["Checkout Squad", "Mobile Squad", "Search Squad"], Texts(await Get(demo, "/api/teams"), "name").Order());
        await Send(demo, HttpMethod.Put, $"/api/auth/squad/{real.Id}", expected: HttpStatusCode.NotFound);
        Assert.Equal(HttpStatusCode.Unauthorized, (await demo.PostAsJsonAsync("/api/auth/join", new JoinSquadRequest(real.JoinCode, "Eve"))).StatusCode);

        var joined = await demo.PostAsJsonAsync("/api/auth/join", new JoinSquadRequest("DEMO-SEARCH", "Visitor"));
        Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
        Assert.False(joined.Headers.Contains("Set-Cookie"));
        Assert.False((await demo.PostAsync("/api/auth/logout", null)).Headers.Contains("Set-Cookie"));
        Assert.Equal(real.Id, (await Get(real.Lead, "/api/auth/session")).GetProperty("teamId").GetGuid());
    }

    [Fact]
    public async Task Roles_WorkAsInARealSquad()
    {
        var demo = await StartDemoAsync();
        Assert.Equal("ScrumMaster", (await Get(demo, "/api/auth/session")).GetProperty("role").GetString());

        await Send(demo, HttpMethod.Post, "/api/auth/join", new JoinSquadRequest("DEMO-CHECKOUT", "Spider-Man"));
        Assert.Equal(HttpStatusCode.Forbidden, (await demo.GetAsync("/api/developer-report")).StatusCode);

        await Send(demo, HttpMethod.Post, "/api/auth/member", new MemberSignInRequest("DEMO-WEBS-R234-5678"));
        Assert.Equal(3, (await Get(demo, "/api/my/feedback")).GetArrayLength());

        await Send(demo, HttpMethod.Post, "/api/auth/verify-pin", new VerifyPinRequest("9999"), HttpStatusCode.Unauthorized);
        await Send(demo, HttpMethod.Post, "/api/auth/verify-pin", new VerifyPinRequest("1234"));
        Assert.NotEqual(0, (await Get(demo, "/api/developer-report")).GetProperty("developers").GetArrayLength());
    }

    [Fact]
    public async Task AFinishedDemo_IsGone_AndNeverFallsBackToRealData()
    {
        var real = await factory.CreateSquadAsync();
        var demo = await StartDemoAsync();
        demo.DefaultRequestHeaders.Add("Cookie", real.Lead.DefaultRequestHeaders.GetValues("Cookie"));

        await Send(demo, HttpMethod.Delete, "/api/demo", expected: HttpStatusCode.NoContent);

        foreach (var path in new[] { "/api/teams", "/api/auth/session", "/api/workitems" })
        {
            Assert.Equal(HttpStatusCode.Gone, (await demo.GetAsync(path)).StatusCode);
        }

        // Without a demo there is nothing to delete.
        Assert.Equal(HttpStatusCode.NoContent, (await real.Lead.DeleteAsync("/api/demo")).StatusCode);
    }

    [Fact]
    public async Task Board_ShowsWhatGoesWrongOnRealBoards()
    {
        var demo = await StartDemoAsync();

        Assert.True((await Send(demo, HttpMethod.Post, "/api/board-connections/test")).GetProperty("succeeded").GetBoolean());
        var sync = await Send(demo, HttpMethod.Post, "/api/board-connections/sync");
        Assert.Equal(4, sync.GetProperty("importedCount").GetInt32());
        Assert.Equal(["Waiting for customer"], sync.GetProperty("unmappedStates").EnumerateArray().Select(state => state.GetString()));

        var titles = Texts(await Get(demo, "/api/workitems"), "title");
        Assert.Contains("Export all invoices of a month", titles);
        Assert.DoesNotContain(titles, title => title.Contains("Winter2026") || title.Contains("ops@"));

        var pullRequests = await Send(demo, HttpMethod.Post, "/api/pullrequests/sync");
        Assert.Equal((2, 1), (pullRequests.GetProperty("importedCount").GetInt32(), pullRequests.GetProperty("unmatchedAuthors").GetArrayLength()));

        // With everybody in the area, and from the beginning.
        var connection = await Get(demo, "/api/board-connections");
        await Send(demo, HttpMethod.Put, "/api/board-connections", new
        {
            organizationUrl = connection.GetProperty("organizationUrl").GetString(),
            projectName = connection.GetProperty("projectName").GetString(),
            assigneeFilter = BoardAssigneeFilter.EveryoneInAreaPath,
            contentPolicy = ContentSensitivityPolicy.MetricsOnly,
            isEnabled = true
        });
        Assert.Equal(0, (await Send(demo, HttpMethod.Post, "/api/board-connections/sync")).GetProperty("createdCount").GetInt32());
        var everything = await Send(demo, HttpMethod.Post, "/api/board-connections/sync?fullResync=true");
        Assert.Equal((6, 2), (everything.GetProperty("importedCount").GetInt32(), everything.GetProperty("createdCount").GetInt32()));
        Assert.Equal(["loki@example-partner.com"], everything.GetProperty("unmatchedAssignees").EnumerateArray().Select(name => name.GetString()));
    }

    [Theory]
    [InlineData("Which blockers have been open longest?", "Open blockers: 2")]
    [InlineData("How is our say-do ratio trending?", "Sprints recorded: 6")]
    [InlineData("What is putting this sprint at risk?", "Committed story points: 38")]
    [InlineData("How is the health score calculated?", "Morale, 15%, Average standup energy score")]
    [InlineData("Is Spider-Man too slow?", "no data about single people")]
    public async Task Chat_AnswersWithoutAModel_AndSaysSo(string question, string expected)
    {
        var demo = await StartDemoAsync();

        var answer = (await Send(demo, HttpMethod.Post, "/api/aicoach/chat", new CopilotChatRequest(question))).GetProperty("answer").GetString()!;

        Assert.Contains(expected, answer);
        if (!question.Contains("Spider-Man", StringComparison.Ordinal)) Assert.Contains("answers without AI", answer);
    }

    [Fact]
    public async Task VoiceStandup_SortsATranscript_WithoutSendingItAnywhere()
    {
        const string transcript = """
            Spider-Man, go ahead. Yesterday I tested the refund. Today I will write to legal again. I am blocked by their answer.
            Iron Man, your turn. The invoice looks fine.
            Loki, do you want to add something? Yesterday I joined the call.
            """;
        var demo = await StartDemoAsync();
        var spiderMan = (await Get(demo, "/api/teammembers")).EnumerateArray().Single(member => member.GetProperty("name").GetString() == "Spider-Man").GetProperty("id").GetGuid();

        var status = await Get(demo, "/api/standup-scribe/status");
        Assert.Equal((false, true), (status.GetProperty("transcriptionAvailable").GetBoolean(), status.GetProperty("draftingAvailable").GetBoolean()));

        var result = (await Send(demo, HttpMethod.Post, "/api/standup-scribe/draft", new DraftStandupsFromTranscriptRequest(transcript, null))).Deserialize<StandupDraftResponse>(ApiFactory.Json)!;
        Assert.Equal(["Loki"], result.UnmatchedSpeakers);
        Assert.Equal(new DraftedStandupDto(spiderMan, "Spider-Man", "Yesterday I tested the refund.", "Today I will write to legal again.", "I am blocked by their answer.", 0.9), result.Drafts[0]);
        Assert.Equal(("The invoice looks fine.", 0.3), (result.Drafts[1].YesterdaySummary, result.Drafts[1].Confidence));
    }

    [Fact]
    public async Task Sprints_AreAlwaysOnTheSeventhWorkingDay()
    {
        var demo = await StartDemoAsync();
        var sprint = (await Get(demo, "/api/sprints")).EnumerateArray().Single(item => item.GetProperty("isActive").GetBoolean());
        var (start, end) = (sprint.GetProperty("startDate").GetDateTime().Date, sprint.GetProperty("endDate").GetDateTime().Date);

        Assert.Equal((7, 10), (WorkingHoursCalculator.CountWorkingDays(start, Today), WorkingHoursCalculator.CountWorkingDays(start, end)));
    }
}
