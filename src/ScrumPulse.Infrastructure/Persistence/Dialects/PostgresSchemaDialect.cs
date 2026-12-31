namespace ScrumPulse.Infrastructure.Persistence.Dialects;

using System.Data.Common;

public class PostgresSchemaDialect : ISchemaDialect
{
    public IReadOnlyList<string> RepairStatements { get; } =
    [
        @"ALTER TABLE ""TeamLeaves"" ADD COLUMN IF NOT EXISTS ""TeamId"" uuid NULL;",
        @"ALTER TABLE ""TeamLeaves"" ADD COLUMN IF NOT EXISTS ""LeaveSlot"" text NOT NULL DEFAULT 'FullDay';",
        @"ALTER TABLE ""TeamLeaves"" ADD COLUMN IF NOT EXISTS ""CreatedBy"" text NULL;",
        @"ALTER TABLE ""TeamLeaves"" ADD COLUMN IF NOT EXISTS ""UpdatedBy"" text NULL;",
        @"ALTER TABLE ""TeamLeaves"" ADD COLUMN IF NOT EXISTS ""IsDeleted"" boolean NOT NULL DEFAULT false;",
        @"ALTER TABLE ""TeamLeaves"" ADD COLUMN IF NOT EXISTS ""Location"" text NOT NULL DEFAULT 'Offshore';",
        @"ALTER TABLE ""TeamLeaves"" ADD COLUMN IF NOT EXISTS ""Reason"" text NOT NULL DEFAULT 'Planned Leave';",
        @"ALTER TABLE ""TeamLeaves"" ADD COLUMN IF NOT EXISTS ""IsApproved"" boolean NOT NULL DEFAULT true;",
        @"ALTER TABLE ""TeamLeaves"" ADD COLUMN IF NOT EXISTS ""LeaveType"" text NOT NULL DEFAULT 'PrivilegeLeave';",
        @"ALTER TABLE ""TeamLeaves"" ADD COLUMN IF NOT EXISTS ""RowVersion"" bytea NULL;",
        @"ALTER TABLE ""WorkItems"" ADD COLUMN IF NOT EXISTS ""TeamId"" uuid NULL;",
        @"ALTER TABLE ""Blockers"" ADD COLUMN IF NOT EXISTS ""TeamId"" uuid NULL;",
        @"ALTER TABLE ""Blockers"" ADD COLUMN IF NOT EXISTS ""BlockedHours"" numeric NOT NULL DEFAULT 0;",
        @"ALTER TABLE ""TeamMembers"" ADD COLUMN IF NOT EXISTS ""TeamId"" uuid NULL;",
        @"ALTER TABLE ""Sprints"" ADD COLUMN IF NOT EXISTS ""TeamId"" uuid NULL;",
        @"ALTER TABLE ""DailyStandups"" ADD COLUMN IF NOT EXISTS ""SprintId"" uuid NULL;",
        @"ALTER TABLE ""DailyStandups"" ADD COLUMN IF NOT EXISTS ""TeamId"" uuid NULL;",
        @"ALTER TABLE ""WorkItems"" ADD COLUMN IF NOT EXISTS ""IsEscapedDefect"" boolean NOT NULL DEFAULT false;",
        @"ALTER TABLE ""WorkItems"" ADD COLUMN IF NOT EXISTS ""DefectRootCause"" text NULL;",
        @"ALTER TABLE ""Teams"" ADD COLUMN IF NOT EXISTS ""DorChecklistJson"" text NULL;",
        @"ALTER TABLE ""Teams"" ADD COLUMN IF NOT EXISTS ""DodChecklistJson"" text NULL;",
        @"ALTER TABLE ""WorkItems"" ADD COLUMN IF NOT EXISTS ""QualityGateResultsJson"" text NULL;",
        @"UPDATE ""TeamLeaves"" SET ""IsDeleted"" = false WHERE ""IsDeleted"" IS NULL;",
        @"UPDATE ""TeamLeaves"" SET ""IsApproved"" = true WHERE ""IsApproved"" IS NULL;",
        @"UPDATE ""TeamLeaves"" SET ""LeaveSlot"" = 'FullDay' WHERE ""LeaveSlot"" IS NULL OR ""LeaveSlot"" = '';",
        @"UPDATE ""TeamLeaves"" SET ""LeaveType"" = 'PrivilegeLeave' WHERE ""LeaveType"" IS NULL OR ""LeaveType"" = '';",
        @"UPDATE ""TeamLeaves"" SET ""Location"" = 'Offshore' WHERE ""Location"" IS NULL OR ""Location"" = '';",
        @"UPDATE ""TeamLeaves"" SET ""Reason"" = 'Planned Leave' WHERE ""Reason"" IS NULL OR ""Reason"" = '';",
        @"UPDATE ""TeamLeaves"" SET ""CreatedBy"" = 'Scrum Master' WHERE ""CreatedBy"" IS NULL OR ""CreatedBy"" = '';",
        @"UPDATE ""TeamLeaves"" SET ""UpdatedBy"" = 'Scrum Master' WHERE ""UpdatedBy"" IS NULL OR ""UpdatedBy"" = '';",
        // Older versions added these, the model does not have them.
        @"DROP INDEX IF EXISTS ""IX_TeamLeaves_TeamMemberId"";",
        @"DROP INDEX IF EXISTS ""IX_TeamLeaves_IsApproved"";",
        @"CREATE UNIQUE INDEX IF NOT EXISTS ""IX_Teams_Slug"" ON ""Teams"" (""Slug"");",
        @"CREATE UNIQUE INDEX IF NOT EXISTS ""IX_Teams_JoinCode"" ON ""Teams"" (""JoinCode"");",
        @"CREATE INDEX IF NOT EXISTS ""IX_Teams_IsActive"" ON ""Teams"" (""IsActive"");",
        // Required columns the model no longer has would reject every new row.
        """
        DO $$
        DECLARE stale record;
        BEGIN
            FOR stale IN
                SELECT table_name, column_name FROM information_schema.columns
                WHERE table_schema = current_schema() AND is_nullable = 'NO' AND (table_name, column_name) IN (
                    ('RetroCards', 'AuthorId'), ('RetroCards', 'SprintId'),
                    ('RetroActionItems', 'SprintId'), ('RetroActionItems', 'OwnerId'), ('RetroActionItems', 'DueDate'),
                    ('TechTalkLogs', 'SpeakerId'), ('TechTalkLogs', 'ScheduledDate'), ('TechTalkLogs', 'SlidesUrl'), ('TechTalkLogs', 'KeyTakeaways'),
                    ('Monthly1on1Feedbacks', 'ReviewerId'), ('Monthly1on1Feedbacks', 'ReviewMonthYear'))
            LOOP
                EXECUTE format('ALTER TABLE %I ALTER COLUMN %I DROP NOT NULL', stale.table_name, stale.column_name);
            END LOOP;
        END $$;
        """
    ];

    public string GetExistingColumnsSql(string tableName) =>
        $"SELECT column_name FROM information_schema.columns WHERE LOWER(table_name) = LOWER('{tableName}');";

    public string ReadColumnName(DbDataReader reader) =>
        reader.GetString(reader.GetOrdinal("column_name"));

    public string MapToSqlType(Type clrType, bool isNullable)
    {
        if (clrType == typeof(bool))
            return isNullable ? "boolean NULL" : "boolean NOT NULL DEFAULT false";

        if (clrType == typeof(int) || clrType == typeof(short) || clrType.IsEnum)
            return isNullable ? "integer NULL" : "integer NOT NULL DEFAULT 0";

        if (clrType == typeof(long))
            return isNullable ? "bigint NULL" : "bigint NOT NULL DEFAULT 0";

        if (clrType == typeof(double) || clrType == typeof(float))
            return isNullable ? "double precision NULL" : "double precision NOT NULL DEFAULT 0";

        if (clrType == typeof(decimal))
            return isNullable ? "numeric NULL" : "numeric NOT NULL DEFAULT 0";

        if (clrType == typeof(byte[]))
            return "bytea NULL";

        if (clrType == typeof(DateTime) || clrType == typeof(DateTimeOffset))
            return isNullable ? "timestamp with time zone NULL" : "timestamp with time zone NOT NULL DEFAULT NOW()";

        if (clrType == typeof(Guid))
            return isNullable ? "uuid NULL" : "uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000'";

        return isNullable ? "text NULL" : "text NOT NULL DEFAULT ''";
    }

    // Any number, but the same for all instances.
    private const long LockKey = 20_261_230_001;

    /// <summary>Long enough for another instance to change a large table.</summary>
    private const int SecondsToWait = 300;

    public async Task<IAsyncDisposable> LockAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        await RunAsync(connection, $"SELECT pg_advisory_lock({LockKey});", cancellationToken);
        return new AdvisoryLock(connection);
    }

    private static async Task RunAsync(DbConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = SecondsToWait;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private sealed class AdvisoryLock(DbConnection connection) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync() =>
            await RunAsync(connection, $"SELECT pg_advisory_unlock({LockKey});", CancellationToken.None);
    }

    public string BuildAddColumnSql(string tableName, string columnName, string sqlType) =>
        $"ALTER TABLE \"{tableName}\" ADD COLUMN IF NOT EXISTS \"{columnName}\" {sqlType};";
}
