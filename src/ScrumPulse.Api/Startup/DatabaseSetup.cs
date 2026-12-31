namespace ScrumPulse.Api.Startup;

using ScrumPulse.Infrastructure.Persistence;

internal static class DatabaseSetup
{
    /// <summary>Creates the database when there is none, and brings an older one up to date.</summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<AppDbContext>>();

        await new DatabaseMigrator(dbContext, logger).MigrateAsync(() =>
            DbInitializer.SeedAsync(dbContext, app.Configuration.GetValue<bool>("SeedDemoData"), logger, app.Configuration["DemoJoinCode"]));
    }
}
