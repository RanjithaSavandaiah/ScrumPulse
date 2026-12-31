namespace ScrumPulse.Tests.Persistence;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Infrastructure;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Migrations.PostgreSql;
using ScrumPulse.Migrations.Sqlite;
using Xunit;

public sealed class DatabaseMigratorTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly AppDbContext _dbContext;

    public DatabaseMigratorTests()
    {
        _connection.Open();
        _dbContext = Context(_connection);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    private static AppDbContext Context(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection, options => options.MigrationsAssembly(DependencyInjection.SqliteMigrations))
            .Options);

    private Task MigrateAsync() => new DatabaseMigrator(_dbContext, NullLogger.Instance).MigrateAsync();

    private static async Task<List<string>> DescribeAsync(AppDbContext dbContext) =>
        await dbContext.Database.SqlQueryRaw<string>("""
            SELECT tables.name || '.' || columns.name || ' ' || columns.type || ' ' || columns."notnull" AS Value
            FROM sqlite_master tables JOIN pragma_table_info(tables.name) columns
            WHERE tables.type = 'table' AND tables.name NOT LIKE 'sqlite_%' AND tables.name NOT LIKE '\_\_%' ESCAPE '\'
            UNION ALL SELECT name FROM sqlite_master WHERE type = 'index' AND name NOT LIKE 'sqlite_%'
            """).OrderBy(line => line).ToListAsync();

    /// <summary>A database as releases without migrations made it.</summary>
    private async Task CreateWithoutMigrationsAsync()
    {
        await _dbContext.GetService<IMigrator>().MigrateAsync("InitialCreate");
        await _dbContext.Database.ExecuteSqlRawAsync("DROP TABLE \"__EFMigrationsHistory\"");
        _dbContext.Sprints.Add(new Sprint { Name = "Kept", Goal = "" });
        await _dbContext.SaveChangesAsync();
    }

    public static TheoryData<IDesignTimeDbContextFactory<AppDbContext>> Databases =>
        [new PostgreSqlContextFactory(), new SqliteContextFactory()];

    [Theory]
    [MemberData(nameof(Databases))]
    public void EveryChangeToTheModel_HasAMigration(IDesignTimeDbContextFactory<AppDbContext> factory)
    {
        using var dbContext = factory.CreateDbContext([]);

        Assert.False(
            dbContext.Database.HasPendingModelChanges(),
            $"The model has changed. Add a migration in {factory.GetType().Namespace}, and one for the other database.");
    }

    [Fact]
    public async Task NewDatabase_IsBuiltByTheMigrations()
    {
        using var createdFromModel = new SqliteConnection("DataSource=:memory:");
        await createdFromModel.OpenAsync();
        using var expected = Context(createdFromModel);
        await expected.Database.EnsureCreatedAsync();

        await MigrateAsync();

        Assert.Equal(await DescribeAsync(expected), await DescribeAsync(_dbContext));
        Assert.Empty(await _dbContext.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    public async Task DatabaseWithoutMigrations_KeepsItsDataAndUsesThemFromThenOn()
    {
        await CreateWithoutMigrationsAsync();
        await _dbContext.Database.ExecuteSqlRawAsync("ALTER TABLE \"WorkItems\" DROP COLUMN \"EstimatedHours\"; DROP TABLE \"MemberSignInCodes\";");

        await MigrateAsync();
        await MigrateAsync();

        Assert.Equal("Kept", (await _dbContext.Sprints.SingleAsync()).Name);
        Assert.Empty(await _dbContext.Database.GetPendingMigrationsAsync());
        Assert.Contains(await DescribeAsync(_dbContext), column => column.StartsWith("WorkItems.EstimatedHours", StringComparison.Ordinal));
        Assert.Empty(await _dbContext.MemberSignInCodes.ToListAsync());
    }

    [Fact]
    public async Task DatabaseThatCannotBeRepaired_StopsTheStartAndNamesWhatIsMissing()
    {
        await CreateWithoutMigrationsAsync();
        await _dbContext.Database.ExecuteSqlRawAsync("DROP TABLE \"KudosCards\"; CREATE VIEW \"KudosCards\" AS SELECT 1 AS \"Id\";");

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(MigrateAsync);

        Assert.Contains("KudosCards.Message", failure.Message, StringComparison.Ordinal);
        Assert.Empty(await _dbContext.Database.GetAppliedMigrationsAsync());
    }
}
