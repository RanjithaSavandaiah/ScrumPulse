namespace ScrumPulse.AI.Services;

using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Logging;
using ScrumPulse.AI.Configuration;
using ScrumPulse.AI.Providers;
using ScrumPulse.Application.Services;

/// <summary>
/// Transcribes audio with Whisper on Groq. The free plan allows about 20 requests a minute and 8 hours of audio
/// a day.
/// </summary>
public sealed class GroqWhisperTranscriptionService(
    HttpClient httpClient,
    ProviderRequestBudgets requestBudgets,
    AgentConfiguration agentConfiguration,
    ILogger<GroqWhisperTranscriptionService> logger) : IAudioTranscriptionService
{
    public const string HttpClientName = "groq-whisper";

    private readonly AudioTranscriptionOptions _options = agentConfiguration.AudioTranscription;
    private readonly string? _apiKey = Environment.GetEnvironmentVariable(agentConfiguration.AudioTranscription.ApiKeyEnvironmentVariable);

    /// <inheritdoc />
    public bool IsAvailable => _options.ApprovedForPersonalData && !string.IsNullOrWhiteSpace(_apiKey);

    /// <inheritdoc />
    public async Task<string?> TranscribeAsync(
        Stream audioStream,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
        {
            logger.LogDebug(
                "Audio transcription skipped: the endpoint is not approved for personal data, or {Variable} is not set.",
                _options.ApiKeyEnvironmentVariable);

            return null;
        }

        if (!requestBudgets.TryReserve(_options.ProviderName))
        {
            logger.LogWarning("Audio transcription skipped: the daily AI request allowance is spent.");
            return null;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, _options.Endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

        using var form = new MultipartFormDataContent();
        var audioContent = new StreamContent(audioStream);
        audioContent.Headers.ContentType = new MediaTypeHeaderValue(_options.AudioContentType);

        form.Add(audioContent, "file", fileName);
        form.Add(new StringContent(_options.Model), "model");

        // Whisper does not tell speakers apart, so plain text is enough.
        form.Add(new StringContent("text"), "response_format");

        if (!string.IsNullOrWhiteSpace(_options.Language))
        {
            form.Add(new StringContent(_options.Language), "language");
        }

        request.Content = form;

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);

            if (response.StatusCode is HttpStatusCode.TooManyRequests)
            {
                requestBudgets.RecordQuotaExhausted(_options.ProviderName, response.Headers.RetryAfter?.Delta);
                logger.LogWarning("Groq rejected the transcription for quota reasons.");
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                // Only the status, the body can contain request details.
                logger.LogError(
                    "Groq transcription failed with status {StatusCode}.",
                    (int)response.StatusCode);

                return null;
            }

            var transcript = (await response.Content.ReadAsStringAsync(cancellationToken)).Trim();

            return string.IsNullOrWhiteSpace(transcript) ? null : transcript;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // Losing one chunk is better than ending the recording.
            logger.LogError(exception, "Groq transcription request failed.");
            return null;
        }
    }
}
