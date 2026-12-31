namespace ScrumPulse.Application.Integration;

using ScrumPulse.Domain.Entities;

/// <summary>
/// Reads from an external board. There is no way to write, so a bug here cannot damage a client's backlog.
/// </summary>
public interface IBoardSyncClient
{
    /// <summary>Null when the connection works, otherwise a message for the user.</summary>
    Task<string?> TestConnectionAsync(BoardConnection connection, CancellationToken cancellationToken = default);

    /// <summary>Reads work items with the dates they changed state.</summary>
    /// <param name="rosterIdentities">Usually email addresses. Used when the connection only imports the squad's own items.</param>
    /// <param name="changedSince">Null reads everything.</param>
    Task<IReadOnlyList<ImportedWorkItem>> FetchWorkItemsAsync(
        BoardConnection connection,
        IReadOnlyCollection<string> rosterIdentities,
        DateTime? changedSince,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ImportedPullRequest>> FetchPullRequestsAsync(
        BoardConnection connection,
        IReadOnlyCollection<string> rosterIdentities,
        CancellationToken cancellationToken = default);
}

