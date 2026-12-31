namespace ScrumPulse.Tests.Api;

using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using ScrumPulse.Api.Controllers;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Enums;
using Xunit;

public sealed class ProductionApiFactory : ApiFactory
{
    protected override string EnvironmentName => "Production";
}

public sealed class SeededApiFactory : ApiFactory
{
    protected override bool SeedDemoData => true;
}

/// <summary>Startup, static pages, probes and the security behaviour that applies to every request.</summary>
public class HostApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("/healthz")]
    [InlineData("/health")]
    public async Task HealthProbe_AnswersWithoutASession(string path)
    {
        Assert.Equal("Healthy", await factory.CreateClient().GetStringAsync(path));
    }

    [Theory]
    [InlineData("/", "home page")]
    [InlineData("/app", "app shell")]
    [InlineData("/app/board-connection", "app shell")]
    [InlineData("/demo", "app shell")]
    [InlineData("/about", "about page")]
    [InlineData("/about/", "about page")]
    [InlineData("/about/index.html", "about page")]
    public async Task PublicPage_IsServedWithoutASession(string path, string expectedTitle)
    {
        Assert.Contains(expectedTitle, await factory.CreateClient().GetStringAsync(path));
    }

    [Theory]
    [InlineData("/no-such-page")]
    [InlineData("/blog/no-such-article")]
    [InlineData("/apple")]
    public async Task UnknownPage_IsNotFoundAndSaysSo(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("no such page", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task UnknownApiAddress_IsNotFoundWithoutAWebPage()
    {
        var response = await factory.CreateClient().GetAsync("/api/no-such-thing");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/privacy", "/privacy-policy")]
    [InlineData("/terms-of-service", "/terms")]
    [InlineData("/dashboard", "/app")]
    public async Task OldAddress_MovesPermanently(string from, string to)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync(from);

        Assert.Equal(HttpStatusCode.MovedPermanently, response.StatusCode);
        Assert.Equal(to, response.Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData("/main-AB12CD34.js", "public, max-age=31536000, immutable")]
    [InlineData("/map.svg", "public, max-age=86400")]
    [InlineData("/about", "no-cache")]
    [InlineData("/app", "no-cache")]
    public async Task File_IsKeptByTheBrowserOnlyWhenItsNameChangesWithItsContent(string path, string expected)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(expected, response.Content.Headers.TryGetValues("Cache-Control", out var values) ? values.Single() : response.Headers.CacheControl!.ToString());
    }

    [Theory]
    [InlineData("/api/workitems")]
    [InlineData("/api/standups")]
    [InlineData("/api/leaves")]
    [InlineData("/api/kudos")]
    [InlineData("/api/executive-reports/export-json")]
    public async Task ApiCall_WithoutASession_IsRejected(string path)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task ApiCall_WithATamperedSession_IsRejected()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", "ScrumPulseSession=not-a-real-token");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/workitems")).StatusCode);
    }

    [Fact]
    public async Task Response_CarriesSecurityHeaders()
    {
        var response = await factory.CreateClient().GetAsync("/healthz");

        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
    }

    [Theory]
    [InlineData("https", "__Host-ScrumPulseSession=", true)]
    [InlineData("http", "ScrumPulseSession=", false)]
    public async Task SessionCookie_IsSecureWhenTheVisitorUsesHttps(string scheme, string name, bool secure)
    {
        var squad = await factory.CreateSquadAsync();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/join") { Content = JsonContent.Create(new JoinSquadRequest(squad.JoinCode, "Anna")) };
        request.Headers.Add("X-Forwarded-Proto", scheme);

        var cookie = Assert.Single((await factory.CreateClient().SendAsync(request)).Headers.GetValues("Set-Cookie"));

        Assert.StartsWith(name, cookie);
        Assert.Equal(secure, cookie.Contains("secure", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("/about")]
    [InlineData("/about/index.html")]
    [InlineData("/no-such-page")]
    public async Task PublicPage_RunsOnlyScriptsWithTheValueOfThisVisit(string path)
    {
        var client = factory.CreateClient();

        var first = await client.GetAsync(path);
        var second = await client.GetAsync(path);

        var nonce = NonceOf(first);
        Assert.Contains($"<script nonce=\"{nonce}\">let page = 1;", await first.Content.ReadAsStringAsync());
        Assert.NotEqual(nonce, NonceOf(second));
        Assert.DoesNotContain("https:", PolicyOf(first));
    }

    [Fact]
    public async Task PublicPageWithAds_AllowsOtherSitesButNoInjectedScript()
    {
        var response = await factory.CreateClient().GetAsync("/blog");

        Assert.Contains($"<script nonce=\"{NonceOf(response)}\" async src=", await response.Content.ReadAsStringAsync());
        Assert.Contains("'strict-dynamic'", PolicyOf(response));
        Assert.Contains("frame-src https:;", PolicyOf(response));
    }

    private static string PolicyOf(HttpResponseMessage response) => Assert.Single(response.Headers.GetValues("Content-Security-Policy"));

    private static string NonceOf(HttpResponseMessage response) => Regex.Match(PolicyOf(response), "'nonce-([A-Za-z0-9+/=]{24})'").Groups[1].Value;

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    [InlineData("not a link")]
    public async Task Link_ThatIsNotAWebAddressIsRefused(string link)
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();

        var talk = await squad.Member.PostAsJsonAsync("/api/techhub/talks", new CreateTechTalkRequest("Signals", anna.Id, SlidesUrl: link));
        var item = await squad.Member.PostAsJsonAsync("/api/workitems", new CreateWorkItemRequest("Login page", PrUrl: link));
        var log = await squad.Member.PostAsJsonAsync("/api/pullrequests", new CreatePullRequestLogRequest(null, anna.Id, null, null, "#1", "Login", link, 0, 0, "", "Merged"));

        Assert.Equal([HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.BadRequest], [talk.StatusCode, item.StatusCode, log.StatusCode]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://example.com/slides")]
    public async Task Link_CanBeLeftOut(string? link)
    {
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync();

        var response = await squad.Member.PostAsJsonAsync("/api/techhub/talks", new CreateTechTalkRequest("Signals", anna.Id, SlidesUrl: link));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("' OR '1'='1")]
    [InlineData("x'; DROP TABLE WorkItems; --")]
    public async Task TextThatLooksLikeSql_IsOnlyText(string text)
    {
        var squad = await factory.CreateSquadAsync();

        var refused = await factory.CreateClient().PostAsJsonAsync("/api/auth/join", new JoinSquadRequest(text, "Eve"));
        var created = await squad.Member.PostAsJsonAsync("/api/workitems", new CreateWorkItemRequest(text, Type: WorkItemType.TaskPbi));

        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.OK), (refused.StatusCode, created.StatusCode));
        Assert.Equal(text, Assert.Single(await squad.Member.GetAsync<List<WorkItemDto>>("/api/workitems")).Title);
    }

    [Fact]
    public async Task ApplicationPage_RunsOnlyTheScriptsOfTheBuild()
    {
        var policy = Assert.Single((await factory.CreateClient().GetAsync("/app")).Headers.GetValues("Content-Security-Policy"));

        Assert.Contains($"script-src 'self' 'sha256-{Convert.ToBase64String(SHA256.HashData("let shell = 1;"u8))}';", policy);
    }

    [Fact]
    public async Task SeveralInstances_DoNotServeOldAnswersFromTheirOwnCache()
    {
        await using var host = factory.WithWebHostBuilder(builder => builder.UseSetting("MultipleInstances", "true"));
        var squad = await factory.CreateSquadAsync();
        var cookie = squad.Member.DefaultRequestHeaders.GetValues("Cookie");
        var client = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", cookie);
        Assert.Empty(await client.GetAsync<List<object>>("/api/sprints"));

        await squad.AddSprintAsync();

        Assert.Single(await client.GetAsync<List<object>>("/api/sprints"));
    }

    [Fact]
    public async Task Swagger_IsAvailableInDevelopment()
    {
        Assert.Contains("ScrumPulse API", await factory.CreateClient().GetStringAsync("/swagger/v1/swagger.json"));
    }

    [Fact]
    public async Task Preflight_AllowsTheLocalFrontEndToSendCookies()
    {
        var response = await SendPreflightAsync(factory, "http://localhost:4200");

        Assert.Equal("http://localhost:4200", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal("true", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Credentials")));
    }

    [Fact]
    public async Task Preflight_RefusesAnUnknownOrigin()
    {
        var response = await SendPreflightAsync(factory, "https://attacker.example");

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    internal static Task<HttpResponseMessage> SendPreflightAsync(ApiFactory host, string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/workitems");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        return host.CreateClient().SendAsync(request);
    }

    [Fact]
    public async Task RepeatedSignInAttempts_AreRateLimited()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Rate-Limit", "1");
        var statuses = new List<HttpStatusCode>();

        for (var attempt = 0; attempt < 4; attempt++)
        {
            statuses.Add((await client.PostAsJsonAsync("/api/auth/join", new JoinSquadRequest("WRONG", "Eve"))).StatusCode);
        }

        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, statuses.Take(3));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[3]);
    }

    [Fact]
    public async Task DevelopmentHost_StartsWithoutASigningKey()
    {
        await using var host = factory.WithWebHostBuilder(builder => builder.UseSetting("Auth:SessionSigningKey", string.Empty));

        Assert.Equal(HttpStatusCode.OK, (await host.CreateClient().GetAsync("/healthz")).StatusCode);
    }
}

public class ProductionHostApiTests(ProductionApiFactory factory) : IClassFixture<ProductionApiFactory>
{
    [Fact]
    public async Task Swagger_IsNotPublished()
    {
        var response = await factory.CreateClient().GetAsync("/swagger/v1/swagger.json");

        Assert.DoesNotContain("ScrumPulse API", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PinGuessing_IsStoppedAfterFiveAttempts()
    {
        var squad = await factory.CreateSquadAsync();
        var statuses = new List<HttpStatusCode>();

        for (var attempt = 0; attempt < 6; attempt++)
        {
            statuses.Add((await squad.Member.PostAsJsonAsync("/api/auth/verify-pin", new VerifyPinRequest("0000"))).StatusCode);
        }

        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, statuses.Take(5));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[5]);
    }

    [Theory]
    [InlineData("CF-Connecting-IP", HttpStatusCode.Unauthorized)]
    [InlineData("", HttpStatusCode.TooManyRequests)]
    public async Task SignInLimit_IsPerVisitorOnlyWhenTheAddressHeaderIsTrusted(string trustedHeader, HttpStatusCode expectedForSecondVisitor)
    {
        await using var host = factory.WithWebHostBuilder(builder => builder.UseSetting("ClientIpHeader", trustedHeader));
        var client = host.CreateClient();
        async Task<HttpStatusCode> JoinFrom(string address)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/join") { Content = JsonContent.Create(new JoinSquadRequest("WRONG", "Eve")) };
            request.Headers.Add("CF-Connecting-IP", address);
            return (await client.SendAsync(request)).StatusCode;
        }

        for (var attempt = 0; attempt < 5; attempt++) await JoinFrom("203.0.113.1");

        Assert.Equal(HttpStatusCode.TooManyRequests, await JoinFrom("203.0.113.1"));
        Assert.Equal(expectedForSecondVisitor, await JoinFrom("203.0.113.2"));
    }

    [Fact]
    public async Task AiEndpoints_AreLimitedPerSquad()
    {
        var squad = await factory.CreateSquadAsync();
        var other = await factory.CreateSquadAsync();
        using var giveUp = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        // Requests over the limit are queued first, then refused once the queue is full.
        async Task<HttpStatusCode?> CallAsync()
        {
            try
            {
                return (await squad.Lead.PostAsync("/api/board-connections/test", null, giveUp.Token)).StatusCode;
            }
            catch (OperationCanceledException)
            {
                return null;
            }
        }

        var statuses = await Task.WhenAll(Enumerable.Range(0, 30).Select(_ => CallAsync()));

        Assert.Contains(HttpStatusCode.TooManyRequests, statuses);
        Assert.Equal(HttpStatusCode.OK, (await other.Lead.PostAsync("/api/board-connections/test", null)).StatusCode);
    }

    [Fact]
    public async Task Preflight_RefusesAnUnknownOrigin()
    {
        var response = await HostApiTests.SendPreflightAsync(factory, "https://attacker.example");

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task UnhandledFailure_ReturnsAProblemWithoutInternalDetail()
    {
        var squad = await factory.CreateSquadAsync();

        // Neither person exists, so the database rejects the row.
        var response = await squad.Member.PostAsJsonAsync(
            "/api/kudos",
            new { senderId = Guid.NewGuid(), receiverId = Guid.NewGuid(), message = "Thanks for the help" });

        var body = await response.Content.ReadAsStringAsync();
        Assert.False(response.IsSuccessStatusCode);
        Assert.DoesNotContain("FOREIGN KEY", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("   at ", body);
    }

    [Fact]
    public void Startup_FailsWithoutASigningKey()
    {
        using var host = factory.WithWebHostBuilder(builder => builder.UseSetting("Auth:SessionSigningKey", string.Empty));

        Assert.ThrowsAny<Exception>(() => host.CreateClient());
    }
}

public class DemoDataApiTests(SeededApiFactory factory) : IClassFixture<SeededApiFactory>
{
    [Fact]
    public async Task DemoSquad_StartsWithSampleData()
    {
        var client = factory.CreateClient();
        var joined = await client.PostAsJsonAsync("/api/auth/join", new JoinSquadRequest(ApiFactory.DemoJoinCode, "Anna"));
        Assert.Equal(HttpStatusCode.OK, joined.StatusCode);

        foreach (var path in new[] { "/api/sprints", "/api/teammembers" })
        {
            Assert.NotEmpty(await client.GetAsync<List<object>>(path));
        }
    }
}

public class SessionApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Member_CanJoinElevateAndLeaveInOneSession()
    {
        var squad = await factory.CreateSquadAsync();
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/join", new JoinSquadRequest(squad.JoinCode, "Anna"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/workitems")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/monthly-feedback")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/verify-pin", new VerifyPinRequest(ApiFactory.Pin))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/monthly-feedback")).StatusCode);

        Assert.True((await client.PostAsync("/api/auth/logout", null)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/workitems")).StatusCode);
    }

    [Theory]
    [InlineData(null, "Anna")]
    [InlineData("SOMECODE", null)]
    public async Task Join_NeedsACodeAndAName(string? code, string? name)
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/join", new JoinSquadRequest(code, name));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task PinAndPersonalCode_CannotBeBlank(string? secret)
    {
        var squad = await factory.CreateSquadAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await squad.Member.PostAsJsonAsync("/api/auth/verify-pin", new VerifyPinRequest(secret))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await squad.Member.PostAsJsonAsync("/api/auth/member", new MemberSignInRequest(secret))).StatusCode);
    }

    [Fact]
    public async Task IdentityHeaders_DoNotGrantAnotherRoleOrSquad()
    {
        var squad = await factory.CreateSquadAsync();
        var other = await factory.CreateSquadAsync();
        await other.AddSprintAsync("Secret sprint");
        squad.Member.DefaultRequestHeaders.Add("X-User-Role", nameof(RoleType.ScrumMaster));
        squad.Member.DefaultRequestHeaders.Add("X-Team-Id", other.Id.ToString());

        Assert.Equal(HttpStatusCode.Forbidden, (await squad.Member.GetAsync("/api/monthly-feedback")).StatusCode);
        Assert.DoesNotContain("Secret sprint", await squad.Member.GetStringAsync("/api/sprints"));
    }
}
