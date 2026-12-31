namespace ScrumPulse.Infrastructure.Persistence.Dialects;

using System.Data.Common;

public class SqliteSchemaDialect : ISchemaDialect
{
    public IReadOnlyList<string> RepairStatements => [];

    public string GetExistingColumnsSql(string tableName) =>
        $"PRAGMA table_info(\"{tableName}\");";

    public string ReadColumnName(DbDataReader reader) =>
        reader.GetString(reader.GetOrdinal("name"));

    public string MapToSqlType(Type clrType, bool isNullable)
    {
        if (clrType == typeof(bool))
            return isNullable ? "INTEGER NULL" : "INTEGER NOT NULL DEFAULT 0";

        if (clrType == typeof(int) || clrType == typeof(long) || clrType == typeof(short) || clrType.IsEnum)
            return isNullable ? "INTEGER NULL" : "INTEGER NOT NULL DEFAULT 0";

        if (clrType == typeof(double) || clrType == typeof(float) || clrType == typeof(decimal))
            return isNullable ? "REAL NULL" : "REAL NOT NULL DEFAULT 0";

        if (clrType == typeof(byte[]))
            return "BLOB NULL";

        if (clrType == typeof(DateTime) || clrType == typeof(DateTimeOffset))
            return isNullable ? "TEXT NULL" : "TEXT NOT NULL DEFAULT '1970-01-01 00:00:00'";

        if (clrType == typeof(Guid))
            return isNullable ? "TEXT NULL" : "TEXT NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000'";

        return isNullable ? "TEXT NULL" : "TEXT NOT NULL DEFAULT ''";
    }

    /// <summary>A file is only used by one instance.</summary>
    public Task<IAsyncDisposable> LockAsync(DbConnection connection, CancellationToken cancellationToken) =>
        Task.FromResult<IAsyncDisposable>(new Nobody());

    private sealed class Nobody : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    public string BuildAddColumnSql(string tableName, string columnName, string sqlType) =>
        $"ALTER TABLE \"{tableName}\" ADD COLUMN \"{columnName}\" {sqlType};";
}
