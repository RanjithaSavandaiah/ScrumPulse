namespace ScrumPulse.Application.Integration;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Services;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;

/// <summary>
/// Board connection and imports of the current squad. The tenant filter of the context limits it to that squad.
/// </summary>
public sealed class BoardConnectionService(
    IAppDbContext dbContext,
    IBoardSyncClient boardSyncClient,
    ICredentialProtector credentialProtector,
    TimeProvider timeProvider,
    ILogger<BoardConnectionService> logger) : IBoardConnectionService
{
    /// <summary>The clocks of the board and this server differ, so each sync goes back a little further.</summary>
    private static readonly TimeSpan IncrementalSyncOverlap = TimeSpan.FromHours(2);

    private readonly ImportedItemWriter importedItemWriter = new(dbContext, timeProvider);

    public async Task<BoardConnectionDto?> GetConnectionAsync(CancellationToken cancellationToken = default)
    {
        var connection = await LoadConnectionAsync(cancellationToken);

        return connection is null ? null : ToDto(connection);
    }

    public async Task<BoardConnectionDto> SaveConnectionAsync(
        SaveBoardConnectionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var connections = await dbContext.BoardConnections.ToListAsync(cancellationToken);
        var connection = connections
            .OrderByDescending(candidate => !string.IsNullOrEmpty(candidate.EncryptedCredential))
            .ThenByDescending(candidate => candidate.UpdatedAtUtc ?? candidate.CreatedAtUtc)
            .FirstOrDefault();

        var isNewConnection = connection is null;
        connection ??= new BoardConnection();

        // A squad has one connection, older rows are removed.
        foreach (var extra in connections.Where(candidate => candidate.Id != connection.Id))
        {
            extra.EncryptedCredential = null;
            extra.IsEnabled = false;
            extra.IsDeleted = true;
        }

        connection.Provider = WorkItemOrigin.AzureDevOps;
        connection.OrganizationUrl = request.OrganizationUrl.Trim().TrimEnd('/');
        connection.ProjectName = request.ProjectName.Trim();
        connection.TeamOrAreaPath = string.IsNullOrWhiteSpace(request.TeamOrAreaPath)
            ? null
            : request.TeamOrAreaPath.Trim();
        connection.AssigneeFilter = request.AssigneeFilter;
        connection.ContentPolicy = request.ContentPolicy;
        connection.IsEnabled = request.IsEnabled;

        if (request.StateMapping is { Count: > 0 })
        {
            connection.StateMappingJson = BoardStateMapping.ToJson(request.StateMapping);
        }

        // Null keeps the token, so correcting a typo does not disconnect the board.
        if (!string.IsNullOrWhiteSpace(request.PersonalAccessToken))
        {
            connection.EncryptedCredential = credentialProtector.Protect(request.PersonalAccessToken.Trim());

            // The old status belongs to the old token.
            connection.LastSyncStatus = null;
        }

        if (isNewConnection)
        {
            dbContext.BoardConnections.Add(connection);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        // Without the organisation, that would show who the clients are.
        logger.LogInformation(
            "Board connection {Action} with assignee filter {AssigneeFilter} and content policy {ContentPolicy}",
            isNewConnection ? "created" : "updated",
            connection.AssigneeFilter,
            connection.ContentPolicy);

        return ToDto(connection);
    }

    public async Task<bool> DeleteConnectionAsync(CancellationToken cancellationToken = default)
    {
        var connections = await dbContext.BoardConnections.ToListAsync(cancellationToken);

        if (connections.Count == 0)
        {
            return false;
        }

        // The rows stay in the table, the tokens must not.
        foreach (var connection in connections)
        {
            connection.EncryptedCredential = null;
            connection.IsEnabled = false;
            connection.IsDeleted = true;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Board connection removed and its stored credential destroyed");

        return true;
    }

    public async Task<BoardConnectionTestResult> TestConnectionAsync(CancellationToken cancellationToken = default)
    {
        var connection = await LoadConnectionAsync(cancellationToken);

        if (connection is null)
        {
            return new BoardConnectionTestResult(false, "No board is connected yet.");
        }

        if (!connection.HasStoredCredential)
        {
            return new BoardConnectionTestResult(
                false,
                "No access token is stored. Add one to connect, or use file import instead.");
        }

        var failure = await boardSyncClient.TestConnectionAsync(connection, cancellationToken);

        connection.LastSyncStatus = failure ?? "Connection verified";
        await dbContext.SaveChangesAsync(cancellationToken);

        return new BoardConnectionTestResult(failure is null, failure);
    }

    public async Task<BoardSyncResultDto> SyncAsync(bool fullResync = false, CancellationToken cancellationToken = default)
    {
        var connection = await LoadConnectionAsync(cancellationToken)
            ?? throw new InvalidOperationException("No board is connected for this squad.");

        if (!connection.IsEnabled)
        {
            return EmptyResult(["The board connection is turned off. Enable it to sync."]);
        }

        if (!connection.HasStoredCredential)
        {
            return EmptyResult(
                ["No access token is stored. Add one, or import an exported file instead."]);
        }

        var rosterMembers = await LoadRosterAsync(cancellationToken);

        // Without email addresses the query returns nothing, which looks like an empty board.
        var rosterIdentities = rosterMembers
            .Select(member => member.Email)
            .Where(email => !string.IsNullOrWhiteSpace(email))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (connection.AssigneeFilter == BoardAssigneeFilter.RosterMembersOnly && rosterIdentities.Length == 0)
        {
            return EmptyResult(
                [
                    "No squad member has a board email address recorded, so there was nothing to " +
                    "match against. Add email addresses to the roster, or switch the connection " +
                    "to import everything under the area path."
                ]);
        }

        var changedSince = fullResync
            ? null
            : connection.LastSyncedAtUtc?.Subtract(IncrementalSyncOverlap);

        IReadOnlyList<ImportedWorkItem> importedItems;

        try
        {
            importedItems = await boardSyncClient.FetchWorkItemsAsync(connection, rosterIdentities, changedSince, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The message can contain details of the organisation.
            connection.LastSyncStatus = "The last sync failed. Check the connection and try again.";
            await dbContext.SaveChangesAsync(cancellationToken);

            logger.LogError(
                exception,
                "Board sync failed with {ExceptionType}",
                exception.GetType().Name);

            return EmptyResult([connection.LastSyncStatus]);
        }

        var result = await importedItemWriter.WriteAsync(
            importedItems,
            connection,
            WorkItemOrigin.AzureDevOps,
            rosterMembers,
            cancellationToken);

        connection.LastSyncedAtUtc = timeProvider.GetUtcNow().UtcDateTime;
        connection.LastSyncItemCount = result.ImportedCount;
        connection.LastSyncStatus = $"Imported {result.ImportedCount} item(s)";

        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Board sync imported {ImportedCount} item(s), {CreatedCount} new, {UnmappedStateCount} unmapped state(s)",
            result.ImportedCount,
            result.CreatedCount,
            result.UnmappedStates.Count);

        return result;
    }

    public async Task<BoardSyncResultDto> ImportFromFileAsync(string csvContent, CancellationToken cancellationToken = default)
    {
        var connection = await LoadConnectionAsync(cancellationToken);

        // File imports need a place for the mapping too, so this creates a connection without a token.
        if (connection is null)
        {
            connection = new BoardConnection
            {
                Provider = WorkItemOrigin.FileImport,
                OrganizationUrl = string.Empty,
                ProjectName = string.Empty,
                IsEnabled = true
            };

            dbContext.BoardConnections.Add(connection);
        }

        var mapping = BoardStateMapping.FromJson(connection.StateMappingJson);
        var parseResult = BoardExportParser.Parse(csvContent, mapping, connection.ContentPolicy);

        if (parseResult.Items.Count == 0)
        {
            return EmptyResult(parseResult.Warnings);
        }

        var rosterMembers = await LoadRosterAsync(cancellationToken);

        var importable = parseResult.Items;
        var excludedCount = 0;

        if (connection.AssigneeFilter == BoardAssigneeFilter.RosterMembersOnly)
        {
            importable = RosterLookup.KeepRosterItems(parseResult.Items, rosterMembers, out excludedCount);
        }

        List<string> warnings = [.. parseResult.Warnings];

        if (excludedCount > 0)
        {
            warnings.Add(
                $"{excludedCount} item(s) assigned to people outside this squad were not " +
                "imported, as the connection is set to roster members only.");
        }

        var result = await importedItemWriter.WriteAsync(
            importable,
            connection,
            WorkItemOrigin.FileImport,
            rosterMembers,
            cancellationToken);

        connection.LastSyncedAtUtc = timeProvider.GetUtcNow().UtcDateTime;
        connection.LastSyncItemCount = result.ImportedCount;
        connection.LastSyncStatus = $"Imported {result.ImportedCount} item(s) from a file";

        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "File import brought in {ImportedCount} item(s), {CreatedCount} new",
            result.ImportedCount,
            result.CreatedCount);

        SortedSet<string> combinedUnmapped =
            [with(StringComparer.OrdinalIgnoreCase), .. result.UnmappedStates, .. parseResult.UnmappedStates ?? []];

        return result with
        {
            UnmappedStates = [.. combinedUnmapped],
            Warnings = [.. warnings, .. result.Warnings]
        };
    }

    private async Task<BoardConnection?> LoadConnectionAsync(CancellationToken cancellationToken)
    {
        var connections = await dbContext.BoardConnections.ToListAsync(cancellationToken);
        return connections
            .OrderByDescending(connection => !string.IsNullOrEmpty(connection.EncryptedCredential))
            .ThenByDescending(connection => connection.UpdatedAtUtc ?? connection.CreatedAtUtc)
            .FirstOrDefault();
    }

    private Task<List<TeamMember>> LoadRosterAsync(CancellationToken cancellationToken) =>
        dbContext.TeamMembers
            .Where(member => member.IsActive)
            .ToListAsync(cancellationToken);

    private BoardSyncResultDto EmptyResult(IReadOnlyList<string> warnings) =>
        new(0, 0, [], [], warnings, timeProvider.GetUtcNow().UtcDateTime);

    private static BoardConnectionDto ToDto(BoardConnection connection) =>
        new(
            connection.Id,
            connection.Provider,
            connection.OrganizationUrl,
            connection.ProjectName,
            connection.TeamOrAreaPath,
            connection.HasStoredCredential,
            connection.AssigneeFilter,
            connection.ContentPolicy,
            connection.IsEnabled,
            connection.LastSyncedAtUtc,
            connection.LastSyncStatus,
            connection.LastSyncItemCount,
            BoardStateMapping.FromJson(connection.StateMappingJson).ToDictionary());
}
