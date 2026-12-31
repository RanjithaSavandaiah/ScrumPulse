namespace ScrumPulse.Infrastructure.Persistence;

using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.Logging;
using ScrumPulse.Infrastructure.Persistence.Dialects;

/// <summary>
/// Adds what a database from before migrations lacks compared to the first one. Do not extend this for new
/// changes, add a migration.
/// </summary>
public sealed class SchemaUpdater(
    AppDbContext context,
    IModel model,
    DbConnection connection,
    ISchemaDialect dialect,
    ILogger? logger = null)
{
    public async Task UpdateAsync()
    {
        await CreateMissingTablesAsync();

        foreach (var statement in dialect.RepairStatements)
        {
            await TryExecuteAsync(statement);
        }

        foreach (var entityType in model.GetEntityTypes())
        {
            await AddMissingColumnsAsync(entityType, TableOf(entityType));
        }

        await CreateMissingIndexesAsync();

        // Leave recorded before squads existed belongs to the squad of the person taking it.
        await TryExecuteAsync("""
            UPDATE "TeamLeaves" SET "TeamId" =
                (SELECT "TeamId" FROM "TeamMembers" WHERE "TeamMembers"."Id" = "TeamLeaves"."TeamMemberId")
            WHERE "TeamId" IS NULL;
            """);
    }

    public async Task<IReadOnlyList<string>> FindMissingAsync()
    {
        List<string> missing = [];

        foreach (var entityType in model.GetEntityTypes())
        {
            var table = TableOf(entityType);
            var existing = await ReadColumnsAsync(table.Name);

            missing.AddRange(entityType.GetProperties()
                .Select(property => property.GetColumnName(table)!)
                .Where(column => !existing.Contains(column))
                .Select(column => $"{table.Name}.{column}"));
        }

        return missing;
    }

    private static StoreObjectIdentifier TableOf(IEntityType entityType) =>
        StoreObjectIdentifier.Create(entityType, StoreObjectType.Table)!.Value;

    /// <summary>Same generator as for a new database.</summary>
    private async Task CreateMissingTablesAsync()
    {
        var operations = context.GetService<IMigrationsModelDiffer>().GetDifferences(null, model.GetRelationalModel());
        var missingTables = new HashSet<string>();

        foreach (var table in operations.OfType<CreateTableOperation>())
        {
            if ((await ReadColumnsAsync(table.Name)).Count == 0)
            {
                missingTables.Add(table.Name);
            }
        }

        var missing = operations
            .Where(operation => operation is ITableMigrationOperation target && missingTables.Contains(target.Table))
            .ToList();

        foreach (var command in context.GetService<IMigrationsSqlGenerator>().Generate(missing, model))
        {
            await TryExecuteAsync(command.CommandText);
        }
    }

    /// <summary>Without the unique ones, existing rows may break them.</summary>
    private async Task CreateMissingIndexesAsync()
    {
        var indexes = context.GetService<IMigrationsModelDiffer>()
            .GetDifferences(null, model.GetRelationalModel())
            .OfType<CreateIndexOperation>()
            .Where(index => !index.IsUnique)
            .ToList();

        foreach (var command in context.GetService<IMigrationsSqlGenerator>().Generate(indexes, model))
        {
            await TryExecuteAsync(command.CommandText.Replace("CREATE INDEX", "CREATE INDEX IF NOT EXISTS", StringComparison.Ordinal));
        }
    }

    private async Task AddMissingColumnsAsync(IEntityType entityType, StoreObjectIdentifier table)
    {
        var existingColumns = await ReadColumnsAsync(table.Name);

        foreach (var property in entityType.GetProperties())
        {
            var columnName = property.GetColumnName(table)!;

            if (!existingColumns.Contains(columnName))
            {
                var clrType = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                await TryExecuteAsync(dialect.BuildAddColumnSql(table.Name, columnName, dialect.MapToSqlType(clrType, property.IsNullable)));
            }
        }

        // Rows written before the audit columns existed.
        var author = table.Name == "TeamLeaves" ? "Scrum Master" : "System";
        await TryExecuteAsync(
            $"UPDATE \"{table.Name}\" SET \"CreatedBy\" = '{author}', \"UpdatedBy\" = '{author}' " +
            "WHERE \"CreatedBy\" IS NULL OR \"CreatedBy\" = '';");
    }

    private async Task<HashSet<string>> ReadColumnsAsync(string tableName)
    {
        HashSet<string> columns = [with(StringComparer.OrdinalIgnoreCase)];

        using var command = connection.CreateCommand();
        command.CommandText = dialect.GetExistingColumnsSql(tableName);
        using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            columns.Add(dialect.ReadColumnName(reader));
        }

        return columns;
    }

    private async Task TryExecuteAsync(string sql)
    {
        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync();
        }
        catch (DbException exception)
        {
            logger?.LogWarning(exception, "Schema update statement failed and was skipped: {Sql}", sql);
        }
    }
}
