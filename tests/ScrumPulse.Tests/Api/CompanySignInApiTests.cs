namespace ScrumPulse.Tests.Api;

using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using ScrumPulse.Api.Controllers;
using ScrumPulse.Api.Middleware;
using ScrumPulse.Api.Security;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Demo;
using Xunit;

/// <summary>Stands in for the sign-in server of a company, such as Microsoft Entra ID.</summary>
public sealed class FakeSignInServer : HttpMessageHandler
{
    public const string Address = "https://login.example/tenant-1";
    public const string ClientId = "scrumpulse-client";
    public const string ClientSecret = "client-secret";

    private readonly RsaSecurityKey _key = new(RSA.Create(2048)) { KeyId = "key-1" };

    public bool IsDown { get; set; }

    public string IdToken { get; set; } = "";

    /// <summary>What the app sent to exchange the code.</summary>
    public Dictionary<string, string> Exchange { get; private set; } = [];

    public string Issue(string nonce, IEnumerable<Claim> claims, string audience = ClientId, SecurityKey? key = null) =>
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            Address, audience, [.. claims, new Claim("sub", "subject-1"), new Claim("nonce", nonce), new Claim("iat", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)],
            DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(5),
            new SigningCredentials(key ?? _key, SecurityAlgorithms.RsaSha256)));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (IsDown) throw new HttpRequestException("No connection");

        object? answer = request.RequestUri!.AbsolutePath switch
        {
            "/tenant-1/.well-known/openid-configuration" => new
            {
                issuer = Address,
                authorization_endpoint = $"{Address}/authorize",
                token_endpoint = $"{Address}/token",
                jwks_uri = $"{Address}/keys"
            },
            "/tenant-1/keys" => new { keys = new[] { PublicKey() } },
            "/tenant-1/token" => await ExchangeAsync(request, cancellationToken),
            _ => null
        };

        return answer is null
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(answer) };
    }

    private async Task<object> ExchangeAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken));
        Exchange = form.ToDictionary(field => field.Key, field => field.Value.ToString());
        return new { token_type = "Bearer", access_token = "unused", id_token = IdToken, expires_in = 300 };
    }

    private object PublicKey()
    {
        var parameters = _key.Rsa.ExportParameters(false);
        return new { kty = "RSA", use = "sig", kid = _key.KeyId, n = Base64UrlEncoder.Encode(parameters.Modulus), e = Base64UrlEncoder.Encode(parameters.Exponent) };
    }
}

public sealed class CompanyApiFactory : ApiFactory
{
    public FakeSignInServer Company { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Sso:Authority", FakeSignInServer.Address);
        builder.UseSetting("Sso:ClientId", FakeSignInServer.ClientId);
        builder.UseSetting("Sso:ClientSecret", FakeSignInServer.ClientSecret);
        builder.UseSetting("Sso:Name", "Avengers account");
        builder.ConfigureServices(services =>
            services.Configure<OpenIdConnectOptions>(CompanySignIn.Scheme, options => options.BackchannelHttpHandler = Company));
    }
}

public class CompanySignInApiTests
{
    private const string NotOnRoster = "/app?signIn=not-on-roster";
    private const string Failed = "/app?signIn=failed";

    [Fact]
    public async Task PersonOnTheRoster_GetsAPersonalSessionOfTheirSquad_ButNotTheRoleOfTheRoster()
    {
        await using var factory = new CompanyApiFactory();
        var squad = await factory.CreateSquadAsync();
        var anna = await squad.AddMemberAsync("Anna", RoleType.ScrumMaster);
        var browser = BrowserFor(factory);

        Assert.Equal("Avengers account", (await SessionOf(browser)).CompanySignInName);
        Assert.Equal("/app", await SignInAsync(factory, browser, new Claim("email", "ANNA@example.com")));

        var session = await SessionOf(browser);
        Assert.Equal((true, squad.Id, "Developer", "Anna", true), (session.IsAuthenticated, session.TeamId, session.Role, session.MemberName, session.IsCompanyAccount));
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.DeleteAsync($"/api/teammembers/{anna.Id}")).StatusCode);

        await squad.Lead.DeleteAsync($"/api/teammembers/{anna.Id}");
        Assert.Null((await SessionOf(browser)).MemberName);
    }

    [Fact]
    public async Task CodeIsExchangedWithTheSecretAndTheProofOfTheSameBrowser()
    {
        await using var factory = new CompanyApiFactory();
        await (await factory.CreateSquadAsync()).AddMemberAsync();
        var browser = BrowserFor(factory);

        var request = await StartAsync(browser);
        await FinishAsync(factory, browser, request, [new Claim("email", "anna@example.com")]);

        var sent = factory.Company.Exchange;
        Assert.Equal(("the-code", FakeSignInServer.ClientSecret, "https://localhost/signin-oidc"), (sent["code"], sent["client_secret"], sent["redirect_uri"]));
        Assert.Equal(request["code_challenge"], Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(sent["code_verifier"]))));
    }

    [Fact]
    public async Task RoleOfTheCompany_MakesSomebodyScrumMaster_WithoutThePin()
    {
        await using var factory = new CompanyApiFactory();
        var squad = await factory.CreateSquadAsync();
        await squad.AddMemberAsync("Anna");
        var bob = await squad.AddMemberAsync("Bob");
        var browser = BrowserFor(factory);

        await SignInAsync(factory, browser, new Claim("preferred_username", "anna@example.com"), new Claim("roles", "ScrumMaster"));

        Assert.Equal("ScrumMaster", (await SessionOf(browser)).Role);
        Assert.Equal(HttpStatusCode.NoContent, (await browser.DeleteAsync($"/api/teammembers/{bob.Id}")).StatusCode);
    }

    [Fact]
    public async Task PersonInTwoSquads_GetsTheOneThatWasOpenLast()
    {
        await using var factory = new CompanyApiFactory();
        var first = await factory.CreateSquadAsync();
        var second = await factory.CreateSquadAsync();
        await first.AddMemberAsync();
        await second.AddMemberAsync();

        foreach (var squad in new[] { first, second })
        {
            var browser = BrowserFor(factory);
            await FinishAsync(factory, browser, await StartAsync(browser, $"?team={squad.Id}"), [new Claim("email", "anna@example.com")]);
            Assert.Equal(squad.Id, (await SessionOf(browser)).TeamId);
        }
    }

    [Fact]
    public async Task SomebodyWhoCannotBeMatchedToOnePerson_GetsNoSession()
    {
        await using var factory = new CompanyApiFactory();
        var squad = await factory.CreateSquadAsync();
        await squad.AddMemberAsync("Anna");
        await squad.SaveAsync(new TeamMember { Name = "One", Email = "twice@example.com" }, new TeamMember { Name = "Two", Email = "Twice@example.com" });
        var browser = BrowserFor(factory);

        Assert.Equal(NotOnRoster, await SignInAsync(factory, browser, new Claim("email", "stranger@example.com")));
        Assert.Equal(NotOnRoster, await SignInAsync(factory, browser, new Claim("email", "twice@example.com")));
        Assert.Equal(NotOnRoster, await SignInAsync(factory, browser, new Claim("preferred_username", "Anna")));
        Assert.Equal(NotOnRoster, await SignInAsync(factory, browser, new Claim("email", "anna@example.com"), new Claim("email_verified", "false", ClaimValueTypes.Boolean)));
        Assert.False((await SessionOf(browser)).IsAuthenticated);
    }

    [Fact]
    public async Task AnswerThatCannotBeTrusted_GivesNoSession()
    {
        await using var factory = new CompanyApiFactory();
        await (await factory.CreateSquadAsync()).AddMemberAsync();
        var browser = BrowserFor(factory);
        Claim[] anna = [new("email", "anna@example.com")];

        var request = await StartAsync(browser);
        Assert.Equal(Failed, await FinishAsync(factory, browser, request, anna, audience: "another-app"));

        request = await StartAsync(browser);
        Assert.Equal(Failed, await FinishAsync(factory, browser, request, anna, key: new RsaSecurityKey(RSA.Create(2048)) { KeyId = "key-1" }));

        request = await StartAsync(browser);
        Assert.Equal(Failed, await FinishAsync(factory, browser, request with { Nonce = "of-another-sign-in" }, anna));

        // The link of an attacker, opened in the browser of somebody else.
        Assert.Equal(Failed, await FinishAsync(factory, BrowserFor(factory), await StartAsync(browser), anna));

        request = await StartAsync(browser);
        var refused = await browser.GetAsync($"/signin-oidc?error=access_denied&state={Uri.EscapeDataString(request.State)}");
        Assert.Equal(Failed, refused.Headers.Location?.OriginalString);
        Assert.False((await SessionOf(browser)).IsAuthenticated);
    }

    [Fact]
    public async Task SignInServerThatIsDown_LeadsBackToTheApp()
    {
        await using var factory = new CompanyApiFactory();
        factory.Company.IsDown = true;

        var response = await BrowserFor(factory).GetAsync("/api/auth/sso");

        Assert.Equal((HttpStatusCode.Redirect, Failed), (response.StatusCode, response.Headers.Location?.OriginalString));
    }

    [Fact]
    public async Task PersonalSignIn_CanBeEndedOnASharedComputer()
    {
        await using var factory = new CompanyApiFactory();
        var squad = await factory.CreateSquadAsync();
        await squad.AddMemberAsync();
        var browser = BrowserFor(factory);
        await SignInAsync(factory, browser, new Claim("email", "anna@example.com"));

        await browser.DeleteAsync("/api/auth/member");

        var session = await SessionOf(browser);
        Assert.Equal((squad.Id, null, false), (session.TeamId, session.MemberName, session.IsCompanyAccount));
    }

    [Fact]
    public async Task Demo_HasNoCompanyAccounts()
    {
        await using var factory = new CompanyApiFactory();
        var demo = BrowserFor(factory);
        demo.DefaultRequestHeaders.Add(DemoMiddleware.Header, (await factory.Services.GetRequiredService<DemoSandboxes>().CreateAsync()).Id);

        Assert.Equal(HttpStatusCode.NotFound, (await demo.GetAsync("/api/auth/sso")).StatusCode);
    }

    [Fact]
    public async Task WithoutConfiguration_NothingOfItExists()
    {
        await using var factory = new ApiFactory();
        var browser = BrowserFor(factory);

        Assert.Null((await SessionOf(browser)).CompanySignInName);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/api/auth/sso")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/signin-oidc?code=x&state=y")).StatusCode);
    }

    [Theory]
    [InlineData("", "", "", null, false)]
    [InlineData("https://login.example/tenant-1", "id", "secret", null, true)]
    [InlineData("https://login.example/tenant-1", "id", "", "together", false)]
    [InlineData("", "id", "secret", "together", false)]
    [InlineData("http://login.example/tenant-1", "id", "secret", "https://", false)]
    [InlineData("tenant-1", "id", "secret", "https://", false)]
    [InlineData("https://login.microsoftonline.com/common/v2.0", "id", "secret", "your own tenant", false)]
    [InlineData("https://login.microsoftonline.com/Organizations", "id", "secret", "your own tenant", false)]
    public void Settings_AreOnlyUsedWhenTheyAreCompleteAndSafe(string authority, string clientId, string clientSecret, string? problem, bool isEnabled)
    {
        var signIn = CompanySignIn.Read(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Sso:Authority"] = authority,
            ["Sso:ClientId"] = clientId,
            ["Sso:ClientSecret"] = clientSecret
        }).Build());

        Assert.Equal((isEnabled, "company account"), (signIn.IsEnabled, signIn.Name));
        if (problem is null) Assert.Null(signIn.Problem);
        else Assert.Contains(problem, signIn.Problem);
    }

    private sealed record AuthorizationRequest(Dictionary<string, string> Fields, string State, string Nonce)
    {
        public string this[string name] => Fields[name];
    }

    private static HttpClient BrowserFor(ApiFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });

    private static Task<SessionStateResponse> SessionOf(HttpClient browser) => browser.GetAsync<SessionStateResponse>("/api/auth/session");

    private static async Task<string?> SignInAsync(CompanyApiFactory factory, HttpClient browser, params Claim[] claims) =>
        await FinishAsync(factory, browser, await StartAsync(browser), claims);

    private static async Task<AuthorizationRequest> StartAsync(HttpClient browser, string query = "")
    {
        var response = await browser.GetAsync($"/api/auth/sso{query}");
        Assert.StartsWith($"{FakeSignInServer.Address}/authorize?", response.Headers.Location?.AbsoluteUri);

        var fields = QueryHelpers.ParseQuery(response.Headers.Location!.Query).ToDictionary(field => field.Key, field => field.Value.ToString());
        return new AuthorizationRequest(fields, fields["state"], fields["nonce"]);
    }

    /// <summary>The visitor signs in there and is sent back. Returns where the app sends the browser then.</summary>
    private static async Task<string?> FinishAsync(
        CompanyApiFactory factory, HttpClient browser, AuthorizationRequest request, Claim[] claims, string audience = FakeSignInServer.ClientId, SecurityKey? key = null)
    {
        factory.Company.IdToken = factory.Company.Issue(request.Nonce, claims, audience, key);
        var response = await browser.GetAsync($"/signin-oidc?code=the-code&state={Uri.EscapeDataString(request.State)}");
        return response.Headers.Location?.OriginalString;
    }
}
