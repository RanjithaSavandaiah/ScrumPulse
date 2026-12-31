namespace ScrumPulse.Application.Services;

using ScrumPulse.Application.DTOs;

/// <summary>Suggests updates per member from a standup transcript. Saving them is up to a person.</summary>
public interface IStandupTranscriptService
{
    bool IsDraftingAvailable { get; }

    /// <summary>Returns drafts without saving them.</summary>
    Task<StandupDraftResponse> DraftFromTranscriptAsync(
        DraftStandupsFromTranscriptRequest request,
        CancellationToken cancellationToken = default);
}
