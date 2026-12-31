namespace ScrumPulse.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using ScrumPulse.Infrastructure.Persistence.Dialects;

/// <summary>
/// Creates or updates the database. Databases from before migrations have tables but no history, so they are
/// brought to the first migration once.
/// </summary>
public sealed class DatabaseMigrator(AppDbContext context, ILogger logger)
{
    /// <param name="seedAsync">Fills in the data that has to be there. Runs before other instances get their turn.</param>
    /// <param name="cancellationToken">Stops the preparation when the application is shut down.</param>
    public async Task MigrateAsync(Func<Task>? seedAsync = null, CancellationToken cancellationToken = default)
    {
        var dialect = SchemaDialectFactory.GetDialect(context.Database)
            ?? throw new NotSupportedException($"{context.Database.ProviderName} is not supported.");
        var database = context.GetService<IRelationalDatabaseCreator>();

        if (!await database.ExistsAsync(cancellationToken))
        {
            await database.CreateAsync(cancellationToken);
        }

        await context.Database.OpenConnectionAsync(cancellationToken);

        try
        {
            // Only one instance may prepare the database.
            await using var turn = await dialect.LockAsync(context.Database.GetDbConnection(), cancellationToken);

            if (await database.HasTablesAsync(cancellationToken) && !(await context.Database.GetAppliedMigrationsAsync(cancellationToken)).Any())
            {
                await BringToFirstMigrationAsync(dialect, cancellationToken);
            }

            await context.Database.MigrateAsync(cancellationToken);

            if (seedAsync is not null)
            {
                await seedAsync();
            }
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    private async Task BringToFirstMigrationAsync(ISchemaDialect dialect, CancellationToken cancellationToken)
    {
        var (id, model) = ReadFirstMigration();
        var updater = new SchemaUpdater(context, model, context.Database.GetDbConnection(), dialect, logger);

        await updater.UpdateAsync();

        if (await updater.FindMissingAsync() is { Count: > 0 } missing)
        {
            // Fail now, not on the first request that needs the missing column.
            throw new InvalidOperationException(
                $"The database could not be brought up to date. Still missing: {string.Join(", ", missing)}. See the warnings above.");
        }

        var history = context.GetService<IHistoryRepository>();
        await history.CreateIfNotExistsAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(history.GetInsertScript(new HistoryRow(id, ProductInfo.GetVersion())), cancellationToken);

        logger.LogInformation("The existing database now uses migrations, starting from {Migration}", id);
    }

    /// <summary>The model as it was then, so that later changes are left to the migrations that make them.</summary>
    private (string Id, IModel Model) ReadFirstMigration()
    {
        var migrations = context.GetService<IMigrationsAssembly>();
        var (id, type) = migrations.Migrations.First();
        var model = migrations.CreateMigration(type, context.Database.ProviderName!).TargetModel;

        return (id, context.GetService<IModelRuntimeInitializer>().Initialize(model, designTime: true));
    }
}
