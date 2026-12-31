namespace ScrumPulse.Migrations.Sqlite;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using ScrumPulse.Infrastructure;
using ScrumPulse.Infrastructure.Persistence;

/// <summary>Used by "dotnet ef" to compare the model with the migrations. No database is opened for that.</summary>
public sealed class SqliteContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("Data Source=:memory:", options => options.MigrationsAssembly(DependencyInjection.SqliteMigrations))
            .Options);
}
