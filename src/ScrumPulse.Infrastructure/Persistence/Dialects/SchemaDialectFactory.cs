namespace ScrumPulse.Infrastructure.Persistence.Dialects;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

public static class SchemaDialectFactory
{
    private static readonly SqliteSchemaDialect SqliteDialect = new();
    private static readonly PostgresSchemaDialect PostgresDialect = new();

    public static ISchemaDialect? GetDialect(DatabaseFacade database)
    {
        if (database.IsSqlite())
        {
            return SqliteDialect;
        }

        var providerName = database.ProviderName;
        if (providerName != null &&
            (providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) ||
             providerName.Contains("PostgreSQL", StringComparison.OrdinalIgnoreCase)))
        {
            return PostgresDialect;
        }

        return null;
    }
}
