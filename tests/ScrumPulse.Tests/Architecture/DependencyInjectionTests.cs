namespace ScrumPulse.Tests.Architecture;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ScrumPulse.AI;
using ScrumPulse.AI.Configuration;
using ScrumPulse.AI.Providers;
using ScrumPulse.Application.CQRS;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.Integration;
using ScrumPulse.Application.Services;
using ScrumPulse.Application.Sagas.WorkItemCompletion;
using ScrumPulse.Infrastructure;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Security;
using Xunit;

/// <summary>
/// Builds the real container so a registration mistake fails here rather than on Render.
/// </summary>
public class DependencyInjectionTests
{
    private static IConfiguration Config(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private static ServiceProvider Build(Dictionary<string, string?> values)
    {
        var configuration = Config(values);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructureServices(configuration);
        services.AddAiServices(configuration);
        services.AddSessionSecurity(configuration, isDevelopment: true);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    [Fact]
    public void SqliteDefault_ResolvesEveryApplicationService()
    {
        using var provider = Build([]);
        using var scope = provider.CreateScope();
        var serviceProvider = scope.ServiceProvider;

        Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", serviceProvider.GetRequiredService<AppDbContext>().Database.ProviderName);
        Assert.Same(serviceProvider.GetRequiredService<AppDbContext>(), serviceProvider.GetRequiredService<IAppDbContext>());
        Assert.NotNull(serviceProvider.GetRequiredService<IMetricsCalculatorService>());
        Assert.NotNull(serviceProvider.GetRequiredService<ITeamPerformanceService>());
        Assert.NotNull(serviceProvider.GetRequiredService<IExportService>());
        Assert.NotNull(serviceProvider.GetRequiredService<IUnitOfWork>());
        Assert.NotNull(serviceProvider.GetRequiredService<ICredentialProtector>());
        Assert.NotNull(serviceProvider.GetRequiredService<IBoardSyncClient>());
        Assert.NotNull(serviceProvider.GetRequiredService<IBoardConnectionService>());
        Assert.NotNull(serviceProvider.GetRequiredService<IPullRequestSyncService>());
        Assert.NotNull(serviceProvider.GetRequiredService<IMediator>());
        Assert.NotNull(serviceProvider.GetRequiredService<WorkItemCompletionSaga>());
        Assert.NotNull(serviceProvider.GetRequiredService<IAiAgentService>());
        Assert.NotNull(serviceProvider.GetRequiredService<IStandupTranscriptService>());
        Assert.NotNull(serviceProvider.GetRequiredService<IAudioTranscriptionService>());
        Assert.NotNull(serviceProvider.GetRequiredService<ISessionTokenIssuer>());
        Assert.Same(provider.GetRequiredService<IIdempotencyStore>(), provider.GetRequiredService<IIdempotencyStore>());
        Assert.Contains(provider.GetServices<IHostedService>(), hostedService => hostedService.GetType().Name == "IdempotencyCleanupService");
        Assert.True(provider.GetRequiredService<SessionSigningKey>().IsEphemeral);
    }

    [Fact]
    public void AgentConfiguration_IsBoundFromSettings_AndEachProviderKeepsItsOwnBudget()
    {
        using var provider = Build(new()
        {
            ["AgentConfiguration:MinQualityScore"] = "75",
            ["AgentConfiguration:Providers:0:Name"] = "groq",
            ["AgentConfiguration:Providers:0:DailyRequestBudget"] = "3",
            ["AgentConfiguration:Providers:1:Name"] = "gemini",
            ["AgentConfiguration:Providers:1:DailyRequestBudget"] = "2"
        });

        Assert.Equal(75, provider.GetRequiredService<AgentConfiguration>().MinQualityScore);

        var budgets = provider.GetRequiredService<ProviderRequestBudgets>();
        Assert.Equal(3, Enumerable.Range(0, 10).Count(_ => budgets.TryReserve("groq")));
        Assert.Equal(2, Enumerable.Range(0, 10).Count(_ => budgets.TryReserve("gemini")));
    }

    [Theory]
    [InlineData("postgres://neon_user:p%40ss@ep-cool.neon.tech:5433/fika", "Host=ep-cool.neon.tech", "Port=5433", "Password=p@ss", "SSL Mode=Require")]
    [InlineData("postgresql://u:p@host/db", "Host=host", "Database=db", "Username=u", "GSS Encryption Mode=Disable")]
    [InlineData("Host=h;Database=d;Username=u;Password=p", "Host=h", "Database=d", "GSS Encryption Mode=Disable", "Password=p")]
    [InlineData("Host=h;GSS Encryption Mode=Prefer", "Host=h", "GSS Encryption Mode=Prefer", "Host=h", "Host=h")]
    public void PostgreSql_NormalisesNeonConnectionStrings(string raw, params string[] expectedFragments)
    {
        using var provider = Build(new()
        {
            ["DatabaseProvider"] = "postgresql",
            ["ConnectionStrings:DefaultConnection"] = raw
        });
        using var scope = provider.CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var connectionString = dbContext.Database.GetConnectionString()!;

        Assert.Equal("Npgsql.EntityFrameworkCore.PostgreSQL", dbContext.Database.ProviderName);
        foreach (var fragment in expectedFragments)
        {
            Assert.Contains(fragment, connectionString, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Equal(1, CountOf(connectionString, "GSS Encryption Mode"));
    }

    [Fact]
    public void PostgreSql_RetriesTransientFailures_ForNeonColdStarts()
    {
        using var provider = Build(new()
        {
            ["DatabaseProvider"] = "PostgreSql",
            ["ConnectionStrings:DefaultConnection"] = "Host=h;Database=d"
        });
        using var scope = provider.CreateScope();

        var strategy = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.CreateExecutionStrategy();

        Assert.True(strategy.RetriesOnFailure);
    }

    [Fact]
    public void SessionSecurity_OutsideDevelopment_RequiresAKey()
    {
        var previous = Environment.GetEnvironmentVariable("SESSION_SIGNING_KEY");
        Environment.SetEnvironmentVariable("SESSION_SIGNING_KEY", null);
        try
        {
            Assert.Throws<InvalidOperationException>(() =>
                new ServiceCollection().AddSessionSecurity(Config([]), isDevelopment: false));

            Assert.Throws<InvalidOperationException>(() =>
                new ServiceCollection().AddSessionSecurity(Config(new() { ["Auth:SessionSigningKey"] = "short" }), isDevelopment: false));

            var key = new ServiceCollection().AddSessionSecurity(
                Config(new() { ["Auth:SessionSigningKey"] = new string('k', 64) }), isDevelopment: false);
            Assert.False(key.IsEphemeral);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SESSION_SIGNING_KEY", previous);
        }
    }

    private static int CountOf(string haystack, string needle) =>
        (haystack.Length - haystack.Replace(needle, string.Empty, StringComparison.OrdinalIgnoreCase).Length) / needle.Length;
}
