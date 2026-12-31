namespace ScrumPulse.Tests.Integration;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Integration;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Services;
using Xunit;

public partial class BoardConnectionServiceTests
{
    private static readonly Guid SquadId = Guid.NewGuid();

    private static readonly DateTime FixedNow = new(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Shared database name, so a context opened to verify a write sees what the service wrote.
    /// </summary>
    private readonly string _databaseName = $"board-connection-{Guid.NewGuid()}";

    private AppDbContext CreateContext() =>
        new(
            new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(_databaseName).Options,
            new TenantContext { CurrentTeamId = SquadId, CurrentUser = "Test" });

    private BoardConnectionService CreateService(AppDbContext dbContext, FakeBoardSyncClient? syncClient = null) =>
        new(
            dbContext,
            syncClient ?? new FakeBoardSyncClient(),
            new PrefixCredentialProtector(),
            new FixedTimeProvider(FixedNow),
            NullLogger<BoardConnectionService>.Instance);

    private static SaveBoardConnectionRequest SaveRequest(
        string? personalAccessToken = "pat-0123456789",
        string projectName = "Delivery",
        BoardAssigneeFilter assigneeFilter = BoardAssigneeFilter.RosterMembersOnly,
        ContentSensitivityPolicy contentPolicy = ContentSensitivityPolicy.MetricsOnly,
        bool isEnabled = true) =>
        new(
            "https://dev.azure.com/contoso",
            projectName,
            TeamOrAreaPath: null,
            personalAccessToken,
            assigneeFilter,
            contentPolicy,
            isEnabled);

    private static ImportedWorkItem Imported(
        string externalId,
        string? assignedToDisplayName = null,
        string? iterationPath = null,
        WorkItemStatus status = WorkItemStatus.InProgress,
        string? boardState = "Active") =>
        new()
        {
            ExternalId = externalId,
            Key = $"AB#{externalId}",
            Title = $"AB#{externalId}",
            Status = status,
            BoardState = boardState,
            AssignedToDisplayName = assignedToDisplayName,
            IterationPath = iterationPath,
            CreatedAtUtc = FixedNow.AddDays(-7)
        };

    private async Task SeedRosterAsync(params TeamMember[] members)
    {
        await using var context = CreateContext();
        context.TeamMembers.AddRange(members);
        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task SaveConnection_KeepsTheStoredCredential_WhenNoNewTokenIsSupplied()
    {
        await using var context = CreateContext();
        var service = CreateService(context);

        await service.SaveConnectionAsync(SaveRequest());
        var updated = await service.SaveConnectionAsync(SaveRequest(personalAccessToken: null, projectName: "Delivery Squad"));

        Assert.True(updated.HasStoredCredential);
        Assert.Equal("Delivery Squad", updated.ProjectName);

        await using var verification = CreateContext();
        var stored = await verification.BoardConnections.SingleAsync();
        Assert.Equal("enc:pat-0123456789", stored.EncryptedCredential);
    }

    [Fact]
    public async Task SaveConnection_ReplacesTheCredentialAndForgetsTheOldVerdict_WhenANewTokenArrives()
    {
        await using var context = CreateContext();
        var service = CreateService(context);

        await service.SaveConnectionAsync(SaveRequest());

        await using (var seeding = CreateContext())
        {
            var connection = await seeding.BoardConnections.SingleAsync();
            connection.LastSyncStatus = "Connection verified";
            await seeding.SaveChangesAsync();
        }

        await using var replacing = CreateContext();
        var replaced = await CreateService(replacing).SaveConnectionAsync(SaveRequest(personalAccessToken: "pat-replacement"));

        Assert.Null(replaced.LastSyncStatus);

        await using var verification = CreateContext();
        Assert.Equal("enc:pat-replacement", (await verification.BoardConnections.SingleAsync()).EncryptedCredential);
    }

    [Fact]
    public async Task SaveConnection_ReturnsOnlyWhetherACredentialExists()
    {
        await using var context = CreateContext();

        var saved = await CreateService(context).SaveConnectionAsync(SaveRequest());

        Assert.True(saved.HasStoredCredential);

        var dtoProperties = saved.GetType().GetProperties().Select(property => property.Name).ToArray();
        Assert.DoesNotContain(nameof(BoardConnection.EncryptedCredential), dtoProperties);
    }

    [Fact]
    public async Task SaveConnection_UpdatesTheOneRow_RatherThanAddingASecond()
    {
        // Two connection rows would mean two stored credentials, one of which nobody is
        // watching and no screen will ever show.
        await using (var first = CreateContext())
        {
            await CreateService(first).SaveConnectionAsync(SaveRequest());
        }

        await using (var second = CreateContext())
        {
            await CreateService(second).SaveConnectionAsync(SaveRequest(projectName: "Renamed"));
        }

        await using var verification = CreateContext();
        var connection = Assert.Single(await verification.BoardConnections.ToListAsync());
        Assert.Equal("Renamed", connection.ProjectName);
    }

    [Fact]
    public async Task SaveConnection_PrioritizesCredentialedConnectionAndRemovesStaleRows()
    {
        await using var seeding = CreateContext();
        seeding.BoardConnections.Add(new BoardConnection
        {
            Provider = WorkItemOrigin.FileImport,
            OrganizationUrl = string.Empty,
            ProjectName = string.Empty,
            EncryptedCredential = null,
            CreatedAtUtc = FixedNow.AddMinutes(-10),
            IsEnabled = true
        });
        seeding.BoardConnections.Add(new BoardConnection
        {
            OrganizationUrl = "https://dev.azure.com/contoso",
            ProjectName = "Old",
            EncryptedCredential = "enc:old",
            CreatedAtUtc = FixedNow.AddMinutes(-20)
        });
        await seeding.SaveChangesAsync();

        await using var context = CreateContext();
        var service = CreateService(context);
        var saved = await service.SaveConnectionAsync(SaveRequest(personalAccessToken: "pat-new-token", projectName: "Core"));

        Assert.True(saved.HasStoredCredential);

        var retrieved = await service.GetConnectionAsync();
        Assert.NotNull(retrieved);
        Assert.True(retrieved.HasStoredCredential);
        Assert.Equal("Core", retrieved.ProjectName);

        await using var verification = CreateContext();
        var allConnections = await verification.BoardConnections.ToListAsync();
        Assert.Single(allConnections);
        Assert.True(allConnections[0].HasStoredCredential);
    }

    [Fact]
    public async Task DeleteConnection_DestroysTheCredentialBeforeTheRowIsSoftDeleted()
    {
        await using var context = CreateContext();
        var service = CreateService(context);
        await service.SaveConnectionAsync(SaveRequest());

        Assert.True(await service.DeleteConnectionAsync());

        await using var verification = CreateContext();
        var removed = await verification.BoardConnections.IgnoreQueryFilters().SingleAsync();

        Assert.True(removed.IsDeleted);
        Assert.False(removed.IsEnabled);
        Assert.Null(removed.EncryptedCredential);
    }

    [Fact]
    public async Task DeleteConnection_ReportsNothingToRemove_WhenNoneIsConfigured()
    {
        await using var context = CreateContext();

        Assert.False(await CreateService(context).DeleteConnectionAsync());
    }

    [Fact]
    public async Task Connection_KeepsItsAreaPathAndStateMapping()
    {
        await using var context = CreateContext();
        var service = CreateService(context);
        Assert.Null(await service.GetConnectionAsync());

        await service.SaveConnectionAsync(SaveRequest() with { TeamOrAreaPath = " Delivery\\Web ", StateMapping = new Dictionary<string, WorkItemStatus> { ["Peer review"] = WorkItemStatus.PrCreated } });

        var saved = (await service.GetConnectionAsync())!;
        Assert.Equal("Delivery\\Web", saved.TeamOrAreaPath);
        Assert.Equal(WorkItemStatus.PrCreated, saved.StateMapping["Peer review"]);
    }

    [Fact]
    public async Task TestConnection_ReportsEachOutcome()
    {
        await using var context = CreateContext();
        Assert.Contains("No board", (await CreateService(context).TestConnectionAsync()).Message);

        await CreateService(context).SaveConnectionAsync(SaveRequest(personalAccessToken: null));
        Assert.Contains("No access token", (await CreateService(context).TestConnectionAsync()).Message);

        await CreateService(context).SaveConnectionAsync(SaveRequest());
        Assert.True((await CreateService(context).TestConnectionAsync()).Succeeded);
        Assert.Equal("Connection verified", context.BoardConnections.Single().LastSyncStatus);

        Assert.Equal("Rejected", (await CreateService(context, new FakeBoardSyncClient { TestConnectionFailure = "Rejected" }).TestConnectionAsync()).Message);
        Assert.Equal("Rejected", context.BoardConnections.Single().LastSyncStatus);
    }

    /// <summary>Board client returning a scripted set of items, or a scripted failure.</summary>
    private sealed class FakeBoardSyncClient : IBoardSyncClient
    {
        public IReadOnlyList<ImportedWorkItem> Items { get; set; } = [];

        public Exception? FetchFailure { get; init; }

        public string? TestConnectionFailure { get; init; }

        public Task<string?> TestConnectionAsync(BoardConnection connection, CancellationToken cancellationToken = default) =>
            Task.FromResult(TestConnectionFailure);

        public Task<IReadOnlyList<ImportedWorkItem>> FetchWorkItemsAsync(
            BoardConnection connection,
            IReadOnlyCollection<string> rosterIdentities,
            DateTime? changedSince,
            CancellationToken cancellationToken = default) =>
            FetchFailure is null ? Task.FromResult(Items) : Task.FromException<IReadOnlyList<ImportedWorkItem>>(FetchFailure);

        public Task<IReadOnlyList<ImportedPullRequest>> FetchPullRequestsAsync(
            BoardConnection connection,
            IReadOnlyCollection<string> rosterIdentities,
            CancellationToken cancellationToken = default) =>
            FetchFailure is null ? Task.FromResult<IReadOnlyList<ImportedPullRequest>>([]) : Task.FromException<IReadOnlyList<ImportedPullRequest>>(FetchFailure);
    }

    /// <summary>Reversible, so a test can see which token was stored.</summary>
    private sealed class PrefixCredentialProtector : ICredentialProtector
    {
        private const string Prefix = "enc:";

        public string Protect(string plainTextCredential) => Prefix + plainTextCredential;

        public string? Unprotect(string encryptedCredential) =>
            encryptedCredential.StartsWith(Prefix, StringComparison.Ordinal)
                ? encryptedCredential[Prefix.Length..]
                : null;
    }

    /// <summary>Clock pinned to a known instant, so a recorded sync time can be asserted exactly.</summary>
    private sealed class FixedTimeProvider(DateTime utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utcNow, TimeSpan.Zero);
    }
}
