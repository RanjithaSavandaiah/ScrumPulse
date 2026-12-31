namespace ScrumPulse.Infrastructure.Persistence.Dialects;

using System.Data.Common;

/// <summary>SQL that differs per database, for databases from before migrations.</summary>
public interface ISchemaDialect
{
    /// <summary>Repairs for databases of older versions, safe to repeat.</summary>
    IReadOnlyList<string> RepairStatements { get; }

    string GetExistingColumnsSql(string tableName);

    string ReadColumnName(DbDataReader reader);

    string MapToSqlType(Type clrType, bool isNullable);

    /// <summary>Other instances wait until this is disposed.</summary>
    Task<IAsyncDisposable> LockAsync(DbConnection connection, CancellationToken cancellationToken);

    string BuildAddColumnSql(string tableName, string columnName, string sqlType);
}
