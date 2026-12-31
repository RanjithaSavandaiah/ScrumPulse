namespace ScrumPulse.Tests.Api;

using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using ScrumPulse.Api.Security;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.Common.Security;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Persistence;

/// <summary>Runs the real application over in-memory HTTP, against its own SQLite file.</summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public const string Pin = "4821";
    public const string DemoJoinCode = "SAMPLE-SQUAD";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"scrumpulse-api-{Guid.NewGuid():N}.db");

    static ApiFactory()
    {
        // The host serves static pages from wwwroot next to its binaries, which a test build lacks.
        var webRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        Directory.CreateDirectory(Path.Combine(webRoot, "about"));
        Directory.CreateDirectory(Path.Combine(webRoot, "not-found"));
        Directory.CreateDirectory(Path.Combine(webRoot, "blog"));
        File.WriteAllText(Path.Combine(webRoot, "index.html"), "<title>home page</title>");
        File.WriteAllText(Path.Combine(webRoot, "index.csr.html"), "<title>app shell</title><script>let shell = 1;</script>");
        File.WriteAllText(Path.Combine(webRoot, "not-found", "index.html"), "<title>no such page</title><script>let page = 1;</script>");
        File.WriteAllText(Path.Combine(webRoot, "main-AB12CD34.js"), "");
        File.WriteAllText(Path.Combine(webRoot, "map.svg"), "<svg></svg>");
        File.WriteAllText(Path.Combine(webRoot, "blog", "index.html"), "<title>blog</title><script async src=\"https://ads.example/adsbygoogle.js\"></script>");
        File.WriteAllText(Path.Combine(webRoot, "about", "index.html"), "<title>about page</title><link rel=\"modulepreload\" href=\"main-AB12CD34.js\"><script>let page = 1;</script>");
    }

    protected virtual string EnvironmentName => "Development";

    protected virtual bool SeedDemoData => false;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_databasePath}");
        builder.UseSetting("Auth:ScrumMasterPin", Pin);
        builder.UseSetting("Auth:SessionSigningKey", "test-signing-key-that-is-long-enough-to-be-valid");
        builder.UseSetting("SeedDemoData", SeedDemoData.ToString());
        builder.UseSetting("DemoJoinCode", DemoJoinCode);
    }

    public async Task<Squad> CreateSquadAsync()
    {
        var id = Guid.NewGuid();
        var team = new Team
        {
            Id = id,
            Name = $"Squad {id:N}",
            Slug = $"squad-{id:N}",
            JoinCode = id.ToString("N")[..8].ToUpperInvariant(),
            IsActive = true
        };

        await WithDatabaseAsync(id, async dbContext =>
        {
            dbContext.Teams.Add(team);
            await dbContext.SaveChangesAsync();
        });

        return new Squad(this, id, team.JoinCode);
    }

    /// <summary>Runs against the database as the given squad, or with no squad when it is null.</summary>
    public async Task WithDatabaseAsync(Guid? teamId, Func<AppDbContext, Task> action)
    {
        await using var scope = Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ITenantContext>().CurrentTeamId = teamId;
        await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public HttpClient ClientFor(Guid teamId, RoleType role)
    {
        // A token from the app's own issuer, so tests are not slowed by the PIN rate limit.
        var token = Services.GetRequiredService<ISessionTokenIssuer>()
            .IssueToken(new TeamSession(teamId, role, $"{role} user"), TimeSpan.FromHours(1));

        var client = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", $"{SessionCookie.InsecureName}={token}");
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            SqliteConnection.ClearAllPools();
            File.Delete(_databasePath);
        }
    }
}

/// <summary>A squad with a client for its lead and one for an ordinary member.</summary>
public sealed class Squad(ApiFactory factory, Guid id, string joinCode)
{
    public Guid Id => id;

    public string JoinCode => joinCode;

    public HttpClient Lead { get; } = factory.ClientFor(id, RoleType.ScrumMaster);

    public HttpClient Member { get; } = factory.ClientFor(id, RoleType.Developer);

    public Task WithDatabaseAsync(Func<AppDbContext, Task> action) => factory.WithDatabaseAsync(id, action);

    public async Task<TeamMember> AddMemberAsync(string name = "Anna", RoleType role = RoleType.Developer)
    {
        var member = new TeamMember { Id = Guid.NewGuid(), Name = name, Email = $"{name.ToLowerInvariant()}@example.com", Role = role, TeamId = id };
        await SaveAsync(member);
        return member;
    }

    public async Task<Sprint> AddSprintAsync(string name = "Sprint 1", bool active = true)
    {
        var sprint = new Sprint
        {
            Id = Guid.NewGuid(),
            Name = name,
            StartDate = DateTime.UtcNow.Date.AddDays(-7),
            EndDate = DateTime.UtcNow.Date.AddDays(7),
            CommittedStoryPoints = 20,
            IsActive = active
        };
        await SaveAsync(sprint);
        return sprint;
    }

    public Task SaveAsync(params object[] entities) => WithDatabaseAsync(async dbContext =>
    {
        dbContext.AddRange(entities);
        await dbContext.SaveChangesAsync();
    });
}

internal static class HttpClientJsonExtensions
{
    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(ApiFactory.Json))!;

    public static async Task<T> GetAsync<T>(this HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        return await response.ReadAsync<T>();
    }
}
