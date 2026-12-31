namespace ScrumPulse.Application.Services;

/// <summary>Turns recorded audio into text.</summary>
public interface IAudioTranscriptionService
{
    bool IsAvailable { get; }

    /// <summary>Null when transcription is not available or returned nothing.</summary>
    Task<string?> TranscribeAsync(Stream audioStream, string fileName, CancellationToken cancellationToken = default);
}
