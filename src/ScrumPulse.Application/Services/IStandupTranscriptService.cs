namespace ScrumPulse.Application.Services;

using ScrumPulse.Application.DTOs;

/// <summary>Turns a standup transcript into updates per member.</summary>
public interface IStandupTranscriptService
{
    bool IsDraftingAvailable { get; }

    /// <summary>Returns drafts without saving them.</summary>
    Task<StandupDraftResponse> DraftFromTranscriptAsync(
        DraftStandupsFromTranscriptRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves the updates without a review step. Unknown names are skipped, and a second run on the same day updates
    /// the entries.
    /// </summary>
    Task<AutoLoggedStandupsResponse> AutoLogFromTranscriptAsync(
        DraftStandupsFromTranscriptRequest request,
        CancellationToken cancellationToken = default);
}
