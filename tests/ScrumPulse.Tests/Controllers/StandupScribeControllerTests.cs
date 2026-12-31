namespace ScrumPulse.Tests.Controllers;

using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.Api.Controllers;
using ScrumPulse.Application.CQRS;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Services;
using ScrumPulse.Infrastructure.Services;
using Xunit;

public class StandupScribeControllerTests
{
    /// <summary>Stands in for the provider, recording what it was handed.</summary>
    private sealed class RecordingTranscriptionService : IAudioTranscriptionService
    {
        public bool IsAvailable { get; init; } = true;

        public string? Result { get; init; } = "Priya finished the migration.";

        public Exception? ThrowOnTranscribe { get; init; }

        public int CallCount { get; private set; }

        public List<string> ReceivedFileNames { get; } = [];

        public List<long> ReceivedByteCounts { get; } = [];

        public async Task<string?> TranscribeAsync(Stream audioStream, string fileName, CancellationToken cancellationToken = default)
        {
            CallCount++;
            ReceivedFileNames.Add(fileName);

            using var buffer = new MemoryStream();
            await audioStream.CopyToAsync(buffer, cancellationToken);
            ReceivedByteCounts.Add(buffer.Length);

            return ThrowOnTranscribe is not null ? throw ThrowOnTranscribe : Result;
        }
    }

    /// <summary>Not exercised by the transcription tests; present to satisfy the constructor.</summary>
    private sealed class StubTranscriptService : IStandupTranscriptService
    {
        public bool IsDraftingAvailable => false;

        public Task<StandupDraftResponse> DraftFromTranscriptAsync(
            DraftStandupsFromTranscriptRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new StandupDraftResponse([], [], false));
    }

    /// <summary>Saving is covered through the API.</summary>
    private sealed class UnusedMediator : IMediator
    {
        public Task<TResult> SendAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<TResult> QueryAsync<TResult>(IQuery<TResult> query, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private static StandupScribeController CreateController(IAudioTranscriptionService transcription) =>
        new(new StubTranscriptService(), transcription, new UnusedMediator(), new TenantContext(), NullLogger<StandupScribeController>.Instance);

    /// <summary>Builds an uploaded file the way the browser's recorder posts one.</summary>
    private static FormFile CreateAudioChunk(string fileName = "standup-chunk-0.webm", int byteCount = 4_096)
    {
        var bytes = Encoding.UTF8.GetBytes(new string('a', byteCount));
        var stream = new MemoryStream(bytes);

        return new FormFile(stream, 0, stream.Length, "audio", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = "audio/webm"
        };
    }

    [Fact]
    public void Status_ReportsEachFeatureSeparately()
    {
        var response = CreateController(new RecordingTranscriptionService()).GetStatus();

        var okResult = Assert.IsType<OkObjectResult>(response.Result);
        Assert.Equal(new StandupScribeStatusResponse(TranscriptionAvailable: true, DraftingAvailable: false), okResult.Value);
    }

    [Fact]
    public async Task Transcribe_ReturnsTheTranscribedText()
    {
        var transcription = new RecordingTranscriptionService();
        var controller = CreateController(transcription);

        var response = await controller.Transcribe(CreateAudioChunk());

        var okResult = Assert.IsType<OkObjectResult>(response.Result);
        var payload = Assert.IsType<AudioChunkTranscriptResponse>(okResult.Value);
        Assert.Equal("Priya finished the migration.", payload.Text);
    }

    [Fact]
    public async Task Transcribe_PassesTheFileNameThrough()
    {
        // The provider recognises the format by the extension.
        var transcription = new RecordingTranscriptionService();
        var controller = CreateController(transcription);

        await controller.Transcribe(CreateAudioChunk("standup-chunk-7.webm"));

        Assert.Equal("standup-chunk-7.webm", Assert.Single(transcription.ReceivedFileNames));
    }

    [Fact]
    public async Task Transcribe_HandsOverAReadableStream()
    {
        var transcription = new RecordingTranscriptionService();
        var controller = CreateController(transcription);

        await controller.Transcribe(CreateAudioChunk(byteCount: 2_048));

        Assert.Equal(2_048, Assert.Single(transcription.ReceivedByteCounts));
    }

    [Fact]
    public async Task Transcribe_ReturnsAnEmptyStringForSilence()
    {
        var transcription = new RecordingTranscriptionService { Result = null };
        var controller = CreateController(transcription);

        var response = await controller.Transcribe(CreateAudioChunk());

        var okResult = Assert.IsType<OkObjectResult>(response.Result);
        var payload = Assert.IsType<AudioChunkTranscriptResponse>(okResult.Value);
        Assert.Equal(string.Empty, payload.Text);
    }

    [Fact]
    public async Task Transcribe_HandlesChunksArrivingBackToBack()
    {
        var transcription = new RecordingTranscriptionService();
        var controller = CreateController(transcription);

        for (var chunkIndex = 0; chunkIndex < 60; chunkIndex++)
        {
            var response = await controller.Transcribe(CreateAudioChunk($"standup-chunk-{chunkIndex}.webm"));
            Assert.IsType<OkObjectResult>(response.Result);
        }

        Assert.Equal(60, transcription.CallCount);
        Assert.Equal(60, transcription.ReceivedFileNames.Distinct().Count());
    }

    [Fact]
    public async Task Transcribe_AcceptsASmallChunk()
    {
        var transcription = new RecordingTranscriptionService();
        var controller = CreateController(transcription);

        var response = await controller.Transcribe(CreateAudioChunk(byteCount: 64));

        Assert.IsType<OkObjectResult>(response.Result);
    }

    [Fact]
    public async Task Transcribe_RejectsAnEmptyUpload()
    {
        var transcription = new RecordingTranscriptionService();
        var controller = CreateController(transcription);

        var response = await controller.Transcribe(CreateAudioChunk(byteCount: 0));

        Assert.IsType<BadRequestObjectResult>(response.Result);
        Assert.Equal(0, transcription.CallCount);
    }

    [Fact]
    public async Task Transcribe_RejectsAMissingUpload()
    {
        var transcription = new RecordingTranscriptionService();
        var controller = CreateController(transcription);

        var response = await controller.Transcribe(audio: null!);

        Assert.IsType<BadRequestObjectResult>(response.Result);
        Assert.Equal(0, transcription.CallCount);
    }

    [Fact]
    public async Task Transcribe_ReportsUnavailableRatherThanFailing()
    {
        var transcription = new RecordingTranscriptionService { IsAvailable = false };
        var controller = CreateController(transcription);

        var response = await controller.Transcribe(CreateAudioChunk());

        var status = Assert.IsType<ObjectResult>(response.Result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, status.StatusCode);
    }

    [Fact]
    public async Task Transcribe_DoesNotCallTheProviderWhenItIsUnavailable()
    {
        // Spending a request against an exhausted allowance only deepens the hole.
        var transcription = new RecordingTranscriptionService { IsAvailable = false };
        var controller = CreateController(transcription);

        await controller.Transcribe(CreateAudioChunk());

        Assert.Equal(0, transcription.CallCount);
    }

    [Fact]
    public async Task Transcribe_ChecksTheUploadBeforeTheProvider()
    {
        var transcription = new RecordingTranscriptionService { IsAvailable = false };
        var controller = CreateController(transcription);

        var response = await controller.Transcribe(CreateAudioChunk(byteCount: 0));

        Assert.IsType<BadRequestObjectResult>(response.Result);
    }

    [Fact]
    public async Task Transcribe_WritesNothingToDisk()
    {
        // Other tests keep their databases in the same folder.
        static string[] Files() => [.. Directory.GetFiles(Path.GetTempPath()).Where(file => !Path.GetFileName(file).StartsWith("scrumpulse-", StringComparison.Ordinal))];
        var filesBefore = Files();

        var controller = CreateController(new RecordingTranscriptionService());
        await controller.Transcribe(CreateAudioChunk());

        Assert.Empty(Files().Except(filesBefore));
    }

    [Fact]
    public async Task Transcribe_PropagatesCancellationToTheProvider()
    {
        // A client that navigates away mid-standup must not leave an upload in flight against
        // a metered allowance.
        var observed = CancellationToken.None;

        var transcription = new DelegatingTranscriptionService((_, _, cancellationToken) =>
        {
            observed = cancellationToken;
            return Task.FromResult<string?>("text");
        });

        var controller = CreateController(transcription);
        using var cancellation = new CancellationTokenSource();

        await controller.Transcribe(CreateAudioChunk(), cancellation.Token);

        Assert.Equal(cancellation.Token, observed);
    }

    private sealed class DelegatingTranscriptionService(
        Func<Stream, string, CancellationToken, Task<string?>> transcribe) : IAudioTranscriptionService
    {
        public bool IsAvailable => true;

        public Task<string?> TranscribeAsync(Stream audioStream, string fileName, CancellationToken cancellationToken = default) =>
            transcribe(audioStream, fileName, cancellationToken);
    }
}
