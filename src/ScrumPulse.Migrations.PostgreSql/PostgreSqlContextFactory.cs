namespace ScrumPulse.Migrations.PostgreSql;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using ScrumPulse.Infrastructure;
using ScrumPulse.Infrastructure.Persistence;

/// <summary>Used by "dotnet ef" to compare the model with the migrations. No database is opened for that.</summary>
public sealed class PostgreSqlContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        // The application runs with this setting, and it decides the type of every date column.
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

        return new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=unused", options => options.MigrationsAssembly(DependencyInjection.PostgreSqlMigrations))
            .Options);
    }
}
