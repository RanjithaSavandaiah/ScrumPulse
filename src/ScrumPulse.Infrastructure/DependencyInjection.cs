namespace ScrumPulse.Infrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Polly;
using ScrumPulse.Application.CQRS;
using ScrumPulse.Application.CQRS.WorkItems;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.Integration;
using ScrumPulse.Application.Sagas.WorkItemCompletion;
using ScrumPulse.Application.Services;
using ScrumPulse.Infrastructure.Demo;
using ScrumPulse.Infrastructure.Integration;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Registration;
using ScrumPulse.Infrastructure.Repositories;
using ScrumPulse.Infrastructure.Security;
using ScrumPulse.Infrastructure.Services;

public static class DependencyInjection
{
    public const string PostgreSqlMigrations = "ScrumPulse.Migrations.PostgreSql";
    public const string SqliteMigrations = "ScrumPulse.Migrations.Sqlite";

    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        var databaseProvider = configuration["DatabaseProvider"] ?? "Sqlite";
        var connectionString = configuration.GetConnectionString("DefaultConnection") ?? "Data Source=ScrumPulse.db";

        if (databaseProvider.Equals("PostgreSql", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedConnStr = NormalizePostgresConnectionString(connectionString);
            services.AddDatabase(dbContextOptions =>
                dbContextOptions.UseNpgsql(normalizedConnStr, npgsqlOptions =>
                {
                    npgsqlOptions.MigrationsAssembly(PostgreSqlMigrations);
                    npgsqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(10),
                        errorCodesToAdd: null
                    );
                }));
        }
        else
        {
            services.AddDatabase(dbContextOptions =>
                dbContextOptions.UseSqlite(connectionString, sqliteOptions =>
                    sqliteOptions.MigrationsAssembly(SqliteMigrations)));
        }

        services.AddScoped<IAppDbContext>(serviceProvider => serviceProvider.GetRequiredService<AppDbContext>());

        services.AddSingleton<DemoSandboxes>();
        services.AddScoped<DemoContext>();
        services.AddScoped<IDemoContext>(serviceProvider => serviceProvider.GetRequiredService<DemoContext>());

        services.AddScoped<ITenantContext, TenantContext>();
        services.AddScoped<IMetricsCalculatorService, MetricsCalculatorService>();
        services.AddScoped<ITeamPerformanceService, TeamPerformanceService>();
        services.AddScoped<IDeveloperReportService, DeveloperReportService>();
        services.AddScoped<IOverviewService, OverviewService>();
        services.AddScoped<IExportService, ExportService>();
        services.AddScoped(typeof(IAsyncRepository<>), typeof(EfRepository<>));
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();

        // Also needed without a board, for the settings and the file import.
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ICredentialProtector, CredentialProtector>();

        services.AddHttpClient<AzureDevOpsSyncClient>(httpClient =>
        {
            // Somebody is waiting for the sync, so the default of 100 seconds is too long.
            httpClient.Timeout = TimeSpan.FromSeconds(30);

            // Azure DevOps requires a user agent.
            httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("ScrumPulse-BoardSync/1.0");
        })
        // The client only reads, so repeating is safe.
        .AddResilienceHandler("board-sync", pipeline => pipeline.AddRetry(new HttpRetryStrategyOptions
        {
            MaxRetryAttempts = 2,
            Delay = TimeSpan.FromMilliseconds(500),
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true
        }));

        services.AddTransient<IBoardSyncClient>(serviceProvider => serviceProvider.GetRequiredService<IDemoContext>().IsActive
            ? new DemoBoardClient(serviceProvider.GetRequiredService<TimeProvider>())
            : serviceProvider.GetRequiredService<AzureDevOpsSyncClient>());

        services.AddScoped<IBoardConnectionService, BoardConnectionService>();
        services.AddScoped<IPullRequestSyncService, PullRequestSyncService>();

        services.AddScoped<DomainEventDispatcher>();

        services.AddSingleton<MemoryIdempotencyStore>();
        services.AddSingleton<IIdempotencyStore>(provider => provider.GetRequiredService<MemoryIdempotencyStore>());
        services.AddHostedService<IdempotencyCleanupService>();

        services.AddScoped<IMediator, AppMediator>();
        services.AddCqrsHandlersFromAssembly(typeof(CreateWorkItemCommand).Assembly);

        services.AddScoped<ValidateQualityGatesStep>();
        services.AddScoped<TransitionWorkItemStatusStep>();
        services.AddScoped<RecalculateSprintVelocityStep>();
        services.AddScoped(provider => new WorkItemCompletionSaga(
            provider.GetRequiredService<ValidateQualityGatesStep>(),
            provider.GetRequiredService<TransitionWorkItemStatusStep>(),
            provider.GetRequiredService<RecalculateSprintVelocityStep>(),
            provider.GetRequiredService<IUnitOfWork>(),
            provider.GetService<ILogger<WorkItemCompletionSaga>>()
        ));

        return services;
    }

    /// <summary>A request of a demo gets the database of that demo, and has no way to reach this one.</summary>
    private static void AddDatabase(this IServiceCollection services, Action<DbContextOptionsBuilder> useDatabase) =>
        services.AddDbContext<AppDbContext>((serviceProvider, dbContextOptions) =>
        {
            if (serviceProvider.GetRequiredService<DemoContext>().Sandbox is { } sandbox) sandbox.Configure(dbContextOptions);
            else useDatabase(dbContextOptions);
        });

    /// <param name="isDevelopment">Allows a temporary key. Elsewhere a missing key stops the app.</param>
    public static SessionSigningKey AddSessionSecurity(
        this IServiceCollection services,
        IConfiguration configuration,
        bool isDevelopment)
    {
        var signingKey = SessionSigningKey.Resolve(configuration, isDevelopment);

        services.AddSingleton(signingKey);
        services.AddSingleton<ISessionTokenIssuer, JwtSessionTokenIssuer>();

        return signingKey;
    }

    public static string NormalizePostgresConnectionString(string connStr)
    {
        string normalized;

        if (connStr.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
            connStr.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var uri = new Uri(connStr);
                var userInfo = uri.UserInfo.Split(':');
                var username = Uri.UnescapeDataString(userInfo[0]);
                var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "";
                var host = uri.Host;
                var port = uri.Port > 0 ? uri.Port : 5432;
                var database = uri.AbsolutePath.TrimStart('/');

                normalized = $"Host={host};Port={port};Database={database};Username={username};Password={password};SSL Mode=Require;Trust Server Certificate=true;";
            }
            catch (Exception exception)
            {
                Console.WriteLine($"[ScrumPulse] Warning: Failed to parse PostgreSQL connection URI: {exception.Message}. Falling back to raw connection string.");
                normalized = connStr;
            }
        }
        else
        {
            normalized = connStr;
        }

        if (!normalized.Contains("GSS Encryption Mode", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized.TrimEnd(';') + ";GSS Encryption Mode=Disable;";
        }

        // The default of 100 is all a small server allows, and two instances have to fit.
        if (!normalized.Contains("Pool Size", StringComparison.OrdinalIgnoreCase))
        {
            normalized += "Maximum Pool Size=40;";
        }

        return normalized;
    }
}
