namespace ScrumPulse.AI.Demo;

using ScrumPulse.Application.Services;

/// <summary>The demo does not record. Nobody should send the sound of a real meeting from it.</summary>
public sealed class NoTranscription : IAudioTranscriptionService
{
    public bool IsAvailable => false;

    public Task<string?> TranscribeAsync(Stream audioStream, string fileName, CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>(null);
}
