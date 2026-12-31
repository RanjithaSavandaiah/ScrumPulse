namespace ScrumPulse.Application.DTOs;

using System.ComponentModel.DataAnnotations;

public record DraftStandupsFromTranscriptRequest(
    [Required(ErrorMessage = "There is no transcript to work from yet.")]
    [StringLength(20000, MinimumLength = 40,
        ErrorMessage = "A transcript needs at least 40 characters before it can be split into updates.")]
    string? Transcript,
    Guid? SprintId);

// MoodScore is a guess of the model.
public record DraftedStandupDto(
    Guid? TeamMemberId,
    string TeamMemberName,
    string YesterdaySummary,
    string TodayPlan,
    string? BlockersText,
    double Confidence,
    int MoodScore);

/// <summary>Not saved yet.</summary>
public record StandupDraftResponse(
    List<DraftedStandupDto> Drafts,
    List<string> UnmatchedSpeakers,
    bool WasModelGenerated);

/// <param name="Text">Empty when the chunk held only silence, which is not a failure.</param>
public record AudioChunkTranscriptResponse(string Text);

public record StandupScribeStatusResponse(bool TranscriptionAvailable, bool DraftingAvailable);

// Skipped speakers are listed, because their update is missing.
public record AutoLoggedStandupsResponse(
    int SavedCount,
    List<string> SavedMemberNames,
    List<string> SkippedSpeakers,
    bool WasModelGenerated);
