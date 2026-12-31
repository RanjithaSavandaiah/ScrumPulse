namespace ScrumPulse.Application.DTOs;

using System.ComponentModel.DataAnnotations;

public record DraftStandupsFromTranscriptRequest(
    [Required(ErrorMessage = "There is no transcript to work from yet.")]
    // What a model on a free plan can read at once. Nothing is cut off, because an update would be missing.
    [StringLength(14000, MinimumLength = 40,
        ErrorMessage = "A transcript needs 40 to 14,000 characters to be split into updates.")]
    string? Transcript,
    Guid? SprintId);

/// <param name="Confidence">How sure the model is that this person said it, from 0 to 1.</param>
public record DraftedStandupDto(
    Guid? TeamMemberId,
    string TeamMemberName,
    string YesterdaySummary,
    string TodayPlan,
    string? BlockersText,
    double Confidence);

/// <summary>Not saved yet.</summary>
public record StandupDraftResponse(
    List<DraftedStandupDto> Drafts,
    List<string> UnmatchedSpeakers,
    bool WasModelGenerated);

/// <param name="Text">Empty when the chunk held only silence, which is not a failure.</param>
public record AudioChunkTranscriptResponse(string Text);

public record StandupScribeStatusResponse(bool TranscriptionAvailable, bool DraftingAvailable);

/// <summary>An update after the Scrum Master has checked it.</summary>
public record ReviewedStandup(
    Guid TeamMemberId,
    [StringLength(1000)] string? YesterdaySummary = null,
    [StringLength(1000)] string? TodayPlan = null,
    [StringLength(1000)] string? BlockersText = null);

public record SaveReviewedStandupsRequest(
    [Required][Length(1, 50)] List<ReviewedStandup> Standups,
    Guid? SprintId = null);

public record SavedStandupsResponse(int SavedCount);
