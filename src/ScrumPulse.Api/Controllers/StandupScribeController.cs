namespace ScrumPulse.Api.Controllers;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ScrumPulse.Api.Filters;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Services;

/// <summary>Standup updates from a recorded call. Audio and transcripts are not stored or logged.</summary>
[Route("api/standup-scribe")]
[EnableRateLimiting("ai")]
[RequireScrumMaster]
public sealed class StandupScribeController(
    IStandupTranscriptService transcriptService,
    IAudioTranscriptionService audioTranscriptionService,
    ILogger<StandupScribeController> logger) : BaseApiController
{
    // Also on the endpoint, so Kestrel rejects large files early.
    private const int MaxAudioUploadBytes = 20 * 1024 * 1024;

    /// <summary>The UI asks this before it starts recording.</summary>
    [HttpGet("status")]
    [ProducesResponseType(typeof(StandupScribeStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public ActionResult<StandupScribeStatusResponse> GetStatus() =>
        Ok(new StandupScribeStatusResponse(
            audioTranscriptionService.IsAvailable,
            transcriptService.IsDraftingAvailable));

    /// <summary>Nothing is stored.</summary>
    [HttpPost("transcribe")]
    [RequestSizeLimit(MaxAudioUploadBytes)]
    [ProducesResponseType(typeof(AudioChunkTranscriptResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<AudioChunkTranscriptResponse>> Transcribe(
        IFormFile audio,
        CancellationToken cancellationToken = default)
    {
        if (audio is null || audio.Length == 0)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "No audio received",
                Detail = "The request contained no audio to transcribe."
            });
        }

        if (!audioTranscriptionService.IsAvailable)
        {
            // The client falls back to pasting text.
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "Transcription unavailable",
                Detail = "No speech-to-text provider approved for personal data is configured."
            });
        }

        await using var audioStream = audio.OpenReadStream();

        var transcript = await audioTranscriptionService.TranscribeAsync(
            audioStream,
            audio.FileName,
            cancellationToken);

        // Only the size, not what was said.
        logger.LogInformation(
            "Transcribed a {ChunkBytes} byte audio chunk into {CharacterCount} characters",
            audio.Length,
            transcript?.Length ?? 0);

        return Ok(new AudioChunkTranscriptResponse(transcript ?? string.Empty));
    }

    /// <summary>Saves without review. Running it again on the same day updates the entries.</summary>
    [HttpPost("auto-log")]
    [ProducesResponseType(typeof(AutoLoggedStandupsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AutoLoggedStandupsResponse>> AutoLog(
        [FromBody] DraftStandupsFromTranscriptRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await transcriptService.AutoLogFromTranscriptAsync(request, cancellationToken);

        logger.LogInformation(
            "Auto-logged {SavedCount} standup(s) from a {TranscriptLength} character transcript; {SkippedCount} speaker(s) unmatched",
            result.SavedCount,
            request.Transcript!.Length,
            result.SkippedSpeakers.Count);

        return Ok(result);
    }

    /// <summary>Returns drafts without saving them.</summary>
    [HttpPost("draft")]
    [ProducesResponseType(typeof(StandupDraftResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<StandupDraftResponse>> Draft(
        [FromBody] DraftStandupsFromTranscriptRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await transcriptService.DraftFromTranscriptAsync(request, cancellationToken);

        // Only the length, not what was said.
        logger.LogInformation(
            "Drafted {DraftCount} standup update(s) from a {TranscriptLength} character transcript (model generated: {WasModelGenerated})",
            result.Drafts.Count,
            request.Transcript!.Length,
            result.WasModelGenerated);

        return Ok(result);
    }
}
