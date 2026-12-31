namespace ScrumPulse.Tests.Persistence;

using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Persistence.Dialects;
using Xunit;

public sealed class SchemaUpdaterTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public SchemaUpdaterTests() => _connection.Open();

    public void Dispose() => _connection.Dispose();

    private static AppDbContext SqliteContext(DbConnection connection) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);

    private static IModel ModelOf(AppDbContext context) => context.GetService<IDesignTimeModel>().Model;

    private static Task UpdateAsync(AppDbContext context) =>
        new SchemaUpdater(context, ModelOf(context), context.Database.GetDbConnection(), new SqliteSchemaDialect(), NullLogger.Instance).UpdateAsync();

    private static List<string> DescribeSchema(DbConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT tables.name || '.' || columns.name || ' ' || columns.type || ' ' || columns."notnull"
            FROM sqlite_master tables JOIN pragma_table_info(tables.name) columns
            WHERE tables.type = 'table' AND tables.name NOT LIKE 'sqlite_%' ORDER BY 1
            """;
        using var reader = command.ExecuteReader();
        var schema = new List<string>();
        while (reader.Read()) schema.Add(reader.GetString(0));
        return schema;
    }

    [Fact]
    public async Task MissingTables_AreCreatedExactlyAsInANewDatabase()
    {
        using var fresh = new SqliteConnection("DataSource=:memory:");
        await fresh.OpenAsync();
        await SqliteContext(fresh).Database.EnsureCreatedAsync();

        await UpdateAsync(SqliteContext(_connection));

        Assert.Equal(DescribeSchema(fresh), DescribeSchema(_connection));
    }

    [Fact]
    public async Task ATableFromAnEarlierRelease_GainsTheColumnsItLacks()
    {
        using (var command = _connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE "Sprints" ("Id" TEXT NOT NULL PRIMARY KEY, "Name" TEXT NOT NULL, "Goal" TEXT NOT NULL,
                    "StartDate" TEXT NOT NULL, "EndDate" TEXT NOT NULL, "IsActive" INTEGER NOT NULL);
                INSERT INTO "Sprints" VALUES ('00000000-0000-0000-0000-000000000001', 'Old', '', '2025-01-06', '2025-01-17', 1);
                """;
            await command.ExecuteNonQueryAsync();
        }

        using var dbContext = SqliteContext(_connection);
        await UpdateAsync(dbContext);

        var sprint = await dbContext.Sprints.SingleAsync();
        Assert.Equal(("Old", "System", 0), (sprint.Name, sprint.CreatedBy, sprint.CommittedStoryPoints));
    }

    [Fact]
    public async Task MissingIndexes_AreAddedToAnOlderDatabase()
    {
        using var dbContext = SqliteContext(_connection);
        await dbContext.Database.EnsureCreatedAsync();
        await dbContext.Database.ExecuteSqlRawAsync("DROP INDEX \"IX_DailyStandups_TeamId\"");

        await UpdateAsync(dbContext);
        await UpdateAsync(dbContext);

        Assert.Equal(1, await dbContext.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sqlite_master WHERE name = 'IX_DailyStandups_TeamId'").SingleAsync());
    }

    [Fact]
    public async Task ATableThatCannotBeChanged_DoesNotStopTheOthers()
    {
        using (var command = _connection.CreateCommand())
        {
            command.CommandText = "CREATE VIEW \"Sprints\" AS SELECT 1 AS \"Id\";";
            await command.ExecuteNonQueryAsync();
        }

        await UpdateAsync(SqliteContext(_connection));

        Assert.Contains(DescribeSchema(_connection), column => column.StartsWith("WorkItems.Title", StringComparison.Ordinal));
    }

    [Fact]
    public async Task LeaveWithoutASquad_IsGivenToTheMembersSquad()
    {
        using var dbContext = SqliteContext(_connection);
        await dbContext.Database.EnsureCreatedAsync();
        var member = new TeamMember { Name = "Anna", TeamId = Guid.NewGuid() };
        dbContext.Add(member);
        dbContext.Add(new TeamLeave { TeamMemberId = member.Id, StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow });
        await dbContext.SaveChangesAsync();

        await UpdateAsync(dbContext);

        Assert.Equal(member.TeamId, Assert.Single(await dbContext.TeamLeaves.AsNoTracking().ToListAsync()).TeamId);
    }

    [Fact]
    public async Task Postgres_CreatesOnlyTheMissingTablesAndRepairsTheRest()
    {
        var connection = new RecordingConnection(existingTable: "Sprints", "Id", "Name", "CreatedBy", "UpdatedBy");
        using var context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql("Host=unused").Options);
        var dialect = Assert.IsType<PostgresSchemaDialect>(SchemaDialectFactory.GetDialect(context.Database));

        await new SchemaUpdater(context, ModelOf(context), connection, dialect).UpdateAsync();

        Assert.DoesNotContain(connection.Executed, sql => sql.StartsWith("CREATE TABLE \"Sprints\"", StringComparison.Ordinal));
        Assert.Contains(connection.Executed, sql => sql.StartsWith("CREATE TABLE \"BoardConnections\"", StringComparison.Ordinal));
        Assert.Contains("ALTER TABLE \"Sprints\" ADD COLUMN IF NOT EXISTS \"DailyWorkingHours\" double precision NOT NULL DEFAULT 0;", connection.Executed);
        Assert.All(dialect.RepairStatements, statement => Assert.Contains(statement, connection.Executed));
    }

    [Fact]
    public void OtherDatabases_HaveNoDialect()
    {
        using var context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"{Guid.NewGuid()}").Options);

        Assert.Null(SchemaDialectFactory.GetDialect(context.Database));
    }

    public static TheoryData<Type, bool, string, string> TypeMappings => new()
    {
        { typeof(bool), false, "INTEGER NOT NULL DEFAULT 0", "boolean NOT NULL DEFAULT false" },
        { typeof(bool), true, "INTEGER NULL", "boolean NULL" },
        { typeof(int), false, "INTEGER NOT NULL DEFAULT 0", "integer NOT NULL DEFAULT 0" },
        { typeof(DayOfWeek), true, "INTEGER NULL", "integer NULL" },
        { typeof(short), true, "INTEGER NULL", "integer NULL" },
        { typeof(long), false, "INTEGER NOT NULL DEFAULT 0", "bigint NOT NULL DEFAULT 0" },
        { typeof(long), true, "INTEGER NULL", "bigint NULL" },
        { typeof(double), false, "REAL NOT NULL DEFAULT 0", "double precision NOT NULL DEFAULT 0" },
        { typeof(float), true, "REAL NULL", "double precision NULL" },
        { typeof(decimal), false, "REAL NOT NULL DEFAULT 0", "numeric NOT NULL DEFAULT 0" },
        { typeof(decimal), true, "REAL NULL", "numeric NULL" },
        { typeof(byte[]), true, "BLOB NULL", "bytea NULL" },
        { typeof(DateTime), false, "TEXT NOT NULL DEFAULT '1970-01-01 00:00:00'", "timestamp with time zone NOT NULL DEFAULT NOW()" },
        { typeof(DateTimeOffset), true, "TEXT NULL", "timestamp with time zone NULL" },
        { typeof(Guid), false, "TEXT NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000'", "uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000'" },
        { typeof(Guid), true, "TEXT NULL", "uuid NULL" },
        { typeof(string), false, "TEXT NOT NULL DEFAULT ''", "text NOT NULL DEFAULT ''" },
        { typeof(string), true, "TEXT NULL", "text NULL" }
    };

    [Theory]
    [MemberData(nameof(TypeMappings))]
    public void AddedColumn_GetsATypeAndASafeDefault(Type type, bool nullable, string sqlite, string postgres)
    {
        Assert.Equal(sqlite, new SqliteSchemaDialect().MapToSqlType(type, nullable));
        Assert.Equal(postgres, new PostgresSchemaDialect().MapToSqlType(type, nullable));
    }

    /// <summary>Reports the columns of one existing table and records every other statement.</summary>
    [SuppressMessage("Usage", "CA2100", Justification = "Nothing is executed.")]
    private sealed class RecordingConnection(string existingTable, params string[] columns) : DbConnection
    {
        public List<string> Executed { get; } = [];

        private string ExistingTable { get; } = existingTable;

        private string[] Columns { get; } = columns;

        [AllowNull]
        public override string ConnectionString { get; set; } = string.Empty;
        public override string Database => string.Empty;
        public override string DataSource => string.Empty;
        public override string ServerVersion => string.Empty;
        public override ConnectionState State => ConnectionState.Open;
        public override void ChangeDatabase(string databaseName) { }
        public override void Close() { }
        public override void Open() { }
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
        protected override DbCommand CreateDbCommand() => new RecordingCommand(this);

        private sealed class RecordingCommand(RecordingConnection owner) : DbCommand
        {
            [AllowNull]
            public override string CommandText { get; set; } = string.Empty;
            public override int CommandTimeout { get; set; }
            public override CommandType CommandType { get; set; }
            public override bool DesignTimeVisible { get; set; }
            public override UpdateRowSource UpdatedRowSource { get; set; }
            protected override DbConnection? DbConnection { get; set; } = owner;
            protected override DbParameterCollection DbParameterCollection => throw new NotSupportedException();
            protected override DbTransaction? DbTransaction { get; set; }
            public override void Cancel() { }
            public override object? ExecuteScalar() => null;
            public override void Prepare() { }
            protected override DbParameter CreateDbParameter() => throw new NotSupportedException();

            public override int ExecuteNonQuery()
            {
                owner.Executed.Add(CommandText.Trim());
                return 0;
            }

            protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
            {
                var table = new DataTable();
                table.Columns.Add("column_name", typeof(string));

                if (CommandText.Contains($"'{owner.ExistingTable}'", StringComparison.Ordinal))
                {
                    foreach (var column in owner.Columns) table.Rows.Add(column);
                }

                return table.CreateDataReader();
            }
        }
    }
}
