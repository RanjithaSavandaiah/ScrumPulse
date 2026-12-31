namespace ScrumPulse.Tests.AI;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.AI.Configuration;
using ScrumPulse.AI.Providers;
using ScrumPulse.AI.Services;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Services;
using Xunit;

/// <summary>Voice standup with a provider that answers: attribution, saving and failover.</summary>
public sealed class VoiceStandupTests : IDisposable
{
    private static readonly DraftStandupsFromTranscriptRequest Transcript =
        new("Priya, go ahead. Yesterday I finished the refunds work. Over to you Tom.", null);

    private readonly TenantContext _tenant = new() { CurrentTeamId = Guid.NewGuid(), CurrentUser = "Priya Desai" };
    private readonly AppDbContext _dbContext;
    private readonly TeamMember _priya = new() { Id = Guid.NewGuid(), Name = "Priya Desai" };
    private readonly TeamMember _tom = new() { Id = Guid.NewGuid(), Name = "Tom Whitfield" };

    public VoiceStandupTests()
    {
        _dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"voice-{Guid.NewGuid()}").Options, _tenant);
        _dbContext.TeamMembers.AddRange(_priya, _tom);
        _dbContext.SaveChanges();
    }

    public void Dispose() => _dbContext.Dispose();

    private (StandupTranscriptService Service, ScriptedProvider Provider) Create(params Func<string>[] replies)
    {
        var configuration = new AgentConfiguration();
        var provider = new ScriptedProvider(replies);
        var budgets = new ProviderRequestBudgets(configuration.Providers, TimeProvider.System, NullLoggerFactory.Instance);
        return (new StandupTranscriptService(_dbContext, provider, budgets, configuration, _tenant, NullLogger<StandupTranscriptService>.Instance), provider);
    }

    private static string Reply(params object[] drafts) =>
        JsonSerializer.Serialize(new { drafts, unmatchedSpeakers = new[] { "Guest" } });

    [Fact]
    public async Task Draft_AttributesUpdatesToTheRosterAndListsEveryoneElse()
    {
        var (service, _) = Create(() => $"Here you go:\n{Reply(
            new { name = " priya desai ", yesterday = " Refunds ", today = " Tests ", blockers = " ", confidence = 1.7, mood = 9 },
            new { name = "Tom Whitfield", blockers = " VPN ", confidence = 0.4 },
            new { name = "Guest", yesterday = "Listened" },
            new { name = "Stranger", yesterday = "Hello" },
            new { name = " ", yesterday = "Nobody" })}\nDone.");

        var result = await service.DraftFromTranscriptAsync(Transcript);

        Assert.True(result.WasModelGenerated);
        Assert.Equal(["Guest", "Stranger"], result.UnmatchedSpeakers);
        Assert.Equal(
            [
                new DraftedStandupDto(_tom.Id, "Tom Whitfield", string.Empty, string.Empty, "VPN", 0.4, 3),
                new DraftedStandupDto(_priya.Id, "priya desai", "Refunds", "Tests", null, 1, 5)
            ],
            result.Drafts);
    }

    [Fact]
    public async Task Draft_TriesTheNextProviderWhenOneCannotHelp()
    {
        var useful = Reply(new { name = "Tom Whitfield", yesterday = "Deployed" });

        foreach (var unusable in new Func<string>[]
        {
            () => throw new HttpRequestException("down"),
            () => string.Empty,
            () => "no structure here",
            () => "{ broken }",
            () => "{\"drafts\":[]}",
            () => "{}"
        })
        {
            var (service, provider) = Create(unusable, () => useful);

            Assert.Equal("Deployed", Assert.Single((await service.DraftFromTranscriptAsync(Transcript)).Drafts).YesterdaySummary);
            Assert.Equal(2, provider.Calls);
        }
    }

    [Fact]
    public async Task Draft_ReturnsThePlainTranscriptWhenEveryProviderFails()
    {
        var (service, _) = Create(() => throw new HttpRequestException("down"));

        var result = await service.DraftFromTranscriptAsync(Transcript);

        Assert.False(result.WasModelGenerated);
        Assert.Null(Assert.Single(result.Drafts).TeamMemberId);
    }

    [Fact]
    public async Task Draft_StopsWhenTheCallerCancels()
    {
        using var cancellation = new CancellationTokenSource();
        var (service, _) = Create(() =>
        {
            cancellation.Cancel();
            throw new OperationCanceledException(cancellation.Token);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.DraftFromTranscriptAsync(Transcript, cancellation.Token));
    }

    [Theory]
    [InlineData("Priya Desai", "AI scribe (via Priya Desai)")]
    [InlineData("", "AI scribe")]
    public async Task AutoLog_SavesNewEntriesMarkedAsTranscribed(string facilitator, string expectedAuthor)
    {
        _tenant.CurrentUser = facilitator;
        var sprintId = Guid.NewGuid();
        var (service, _) = Create(() => Reply(new { name = "Tom Whitfield", yesterday = "Deployed", today = "Monitor", mood = 4 }));

        var result = await service.AutoLogFromTranscriptAsync(Transcript with { SprintId = sprintId });

        Assert.Equal((1, "Tom Whitfield", "Guest"), (result.SavedCount, Assert.Single(result.SavedMemberNames), Assert.Single(result.SkippedSpeakers)));
        var saved = Assert.Single(await _dbContext.DailyStandups.ToListAsync());
        Assert.Equal(
            (_tom.Id, (Guid?)sprintId, "Deployed", "Monitor", 4, expectedAuthor),
            (saved.TeamMemberId, saved.SprintId, saved.YesterdaySummary, saved.TodayPlan, saved.MoodScore, saved.CreatedBy));
    }

    [Fact]
    public async Task AutoLog_UpdatesTheEntryAlreadyTranscribedToday()
    {
        var sprintId = Guid.NewGuid();
        var (first, _) = Create(() => Reply(new { name = "Tom Whitfield", yesterday = "Deployed" }));
        await first.AutoLogFromTranscriptAsync(Transcript with { SprintId = sprintId });
        var (second, _) = Create(() => Reply(new { name = "Tom Whitfield", yesterday = "Deployed twice", today = "Rest", blockers = "Tired" }));

        await second.AutoLogFromTranscriptAsync(Transcript);

        var saved = Assert.Single(await _dbContext.DailyStandups.ToListAsync());
        Assert.Equal(("Deployed twice", "Rest", "Tired", (Guid?)sprintId), (saved.YesterdaySummary, saved.TodayPlan, saved.BlockersText, saved.SprintId));
    }

    private sealed class ScriptedProvider(Func<string>[] replies) : IAgentProvider
    {
        private static readonly string[] Names = ["Groq", "Gemini"];

        public int Calls { get; private set; }

        public bool IsLiveInferenceAvailable => true;

        public IReadOnlyList<ProvisionedAgent> BuildAgentChain(string instructions, string agentName, IReadOnlyList<AITool>? tools = null) =>
            [.. replies.Select((reply, index) => new ProvisionedAgent(
                Names[index],
                new ChatClientAgent(new ScriptedChatClient(() => { Calls++; return reply(); }), instructions, agentName)))];
    }

    private sealed class ScriptedChatClient(Func<string> reply) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, reply())));

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}

/// <summary>The speech-to-text client, against a scripted HTTP endpoint.</summary>
public sealed class SpeechToTextTests : IDisposable
{
    private const string KeyVariable = "SP_TEST_SPEECH_KEY";
    private readonly AgentConfiguration _configuration = new();
    private string _sent = string.Empty;
    private int _calls;

    public SpeechToTextTests()
    {
        Environment.SetEnvironmentVariable(KeyVariable, "key");
        _configuration.AudioTranscription.ApiKeyEnvironmentVariable = KeyVariable;
    }

    public void Dispose() => Environment.SetEnvironmentVariable(KeyVariable, null);

    private GroqWhisperTranscriptionService Create(Func<HttpResponseMessage> respond) =>
        new(
            new HttpClient(new ScriptedHandler(async request =>
            {
                _calls++;
                _sent = await request.Content!.ReadAsStringAsync();
                return respond();
            })),
            new ProviderRequestBudgets(_configuration.Providers, TimeProvider.System, NullLoggerFactory.Instance),
            _configuration,
            NullLogger<GroqWhisperTranscriptionService>.Instance);

    private static Task<string?> Transcribe(GroqWhisperTranscriptionService service, CancellationToken cancellationToken = default) =>
        service.TranscribeAsync(new MemoryStream([1, 2, 3]), "chunk.webm", cancellationToken);

    private static HttpResponseMessage Text(string text) => new(HttpStatusCode.OK) { Content = new StringContent(text) };

    [Theory]
    [InlineData(" Hello team \n", "Hello team")]
    [InlineData("  ", null)]
    public async Task Transcript_IsTrimmedAndEmptyAudioGivesNothing(string reply, string? expected)
    {
        Assert.Equal(expected, await Transcribe(Create(() => Text(reply))));
    }

    [Theory]
    [InlineData("en", true)]
    [InlineData("", false)]
    public async Task Language_IsSentOnlyWhenConfigured(string language, bool expected)
    {
        _configuration.AudioTranscription.Language = language;

        await Transcribe(Create(() => Text("ok")));

        Assert.Equal(expected, _sent.Contains("name=language", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ProviderError_LosesOneChunkOnly()
    {
        Assert.Null(await Transcribe(Create(() => new HttpResponseMessage(HttpStatusCode.InternalServerError))));
        Assert.Null(await Transcribe(Create(() => throw new HttpRequestException("down"))));
    }

    [Fact]
    public async Task QuotaRejection_PausesFurtherRequests()
    {
        var service = Create(() =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(5));
            return response;
        });

        Assert.Null(await Transcribe(service));
        Assert.Null(await Transcribe(service));
        Assert.Equal(1, _calls);
    }

    [Fact]
    public async Task UnknownProvider_HasNoBudgetToSpend()
    {
        _configuration.AudioTranscription.ProviderName = "Unlisted";

        Assert.Null(await Transcribe(Create(() => Text("ok"))));
        Assert.Equal(0, _calls);
    }

    [Fact]
    public async Task Cancellation_IsPassedOn()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Transcribe(Create(() => Text("ok")), cancellation.Token));
    }

    private sealed class ScriptedHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return respond(request);
        }
    }
}
