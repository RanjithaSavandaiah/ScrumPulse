namespace ScrumPulse.Infrastructure.Demo;

using System.Runtime.CompilerServices;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Security;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Persistence;

/// <summary>
/// The private copy of the sample squads of one visitor. It is a database in memory, so nothing a visitor does can
/// reach real data, and it is gone when it is disposed.
/// </summary>
public sealed class DemoSandbox : IDisposable
{
    /// <summary>For the Scrum Master role in the demo. Not a secret, the demo shows it.</summary>
    public const string Pin = "1234";

    /// <summary>4 MB, in pages of 4 KB. The sample data takes a fifth of it, and the free server has little memory.</summary>
    private const string LimitSize = "PRAGMA max_page_count = 1000";

    private readonly string _connectionString;

    // A database in memory exists as long as somebody is connected to it.
    private readonly SqliteConnection _keepAlive;
    private StrongBox<TeamSession> _session;

    private DemoSandbox(string id)
    {
        Id = id;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = $"demo-{id}",
            Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Shared,
            // A pool would stay connected and keep the database.
            Pooling = false
        }.ToString();
        _keepAlive = new SqliteConnection(_connectionString);
        _session = new StrongBox<TeamSession>();
    }

    /// <summary>Whoever knows it can use this demo. Random, and only kept in the tab of the visitor.</summary>
    public string Id { get; }

    /// <summary>A real session is in a signed cookie. This one is here, so a demo never changes the real one.</summary>
    public TeamSession Session
    {
        get => _session.Value;
        set => _session = new StrongBox<TeamSession>(value);
    }

    public static async Task<DemoSandbox> CreateAsync(string id, DateTime now, CancellationToken cancellationToken)
    {
        var sandbox = new DemoSandbox(id);

        try
        {
            await sandbox._keepAlive.OpenAsync(cancellationToken);
            await using (var limit = sandbox._keepAlive.CreateCommand())
            {
                limit.CommandText = LimitSize;
                await limit.ExecuteNonQueryAsync(cancellationToken);
            }

            var options = new DbContextOptionsBuilder<AppDbContext>();
            sandbox.Configure(options);
            await using var dbContext = new AppDbContext(options.Options);

            await dbContext.Database.EnsureCreatedAsync(cancellationToken);
            var firstSquad = DemoData.AddTo(dbContext, now);
            foreach (var entry in dbContext.ChangeTracker.Entries<BaseEntity>()) entry.Entity.CreatedBy = DemoData.ScrumMasterName;
            await dbContext.SaveChangesAsync(cancellationToken);

            sandbox.Session = new TeamSession(firstSquad.Id, RoleType.ScrumMaster, DemoData.ScrumMasterName);
            return sandbox;
        }
        catch
        {
            sandbox.Dispose();
            throw;
        }
    }

    public void Configure(DbContextOptionsBuilder options) => options.UseSqlite(_connectionString);

    public void Dispose() => _keepAlive.Dispose();
}
