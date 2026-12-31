namespace ScrumPulse.Tests.AI;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.AI.Configuration;
using ScrumPulse.AI.Evaluation;
using ScrumPulse.AI.Providers;
using ScrumPulse.AI.Retrieval;
using ScrumPulse.AI.Services;
using ScrumPulse.AI.Strategies;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Infrastructure.Services;
using Xunit;

/// <summary>Scripted chat clients, so no model is called.</summary>
public class MicrosoftAgentServiceLiveTests
{
    private const string GoodInsight = """
        Here you go:
        ```json
        {"title":"  Sprint health  ","summary":" Delivery is on track ",
         "keyFindings":["Velocity 30 points","Review latency 4 hrs","Confidence 8/10"," "],
         "recommendations":["Prioritize blocker triage this week","Schedule pairing sessions for reviews"],
         "riskLevel":"low"}
        ```
        """;

    private static (MicrosoftAgentService Service, ScriptedProvider Provider, ProviderRequestBudgets Budgets) Create(
        int dailyLimit = 10,
        bool live = true,
        AgentConfiguration? configuration = null,
        IEnumerable<IInsightGenerator>? generators = null,
        MemoryIdempotencyStore? cache = null,
        Guid? teamId = null,
        params Func<string>[] providerReplies)
    {
        var provider = new ScriptedProvider(live, providerReplies);
        var budgets = new ProviderRequestBudgets(
            providerReplies.Select((_, index) => new AiProviderOptions { Name = $"provider-{index}", DailyRequestBudget = dailyLimit }),
            TimeProvider.System,
            NullLoggerFactory.Instance);
        var service = new MicrosoftAgentService(
            new FixedRetriever(),
            cache ?? new MemoryIdempotencyStore(),
            provider,
            budgets,
            new TenantContext { CurrentTeamId = teamId },
            configuration ?? new AgentConfiguration(),
            new AiResponseEvaluator(),
            generators ?? [new IndividualInsightGenerator(), new SprintInsightGenerator(), new CompanyInsightGenerator()],
            NullLogger<MicrosoftAgentService>.Instance);
        return (service, provider, budgets);
    }

    [Fact]
    public async Task Insight_FromHealthyProvider_IsParsedAndNormalised()
    {
        var (service, provider, _) = Create(providerReplies: () => GoodInsight);

        var result = await service.GenerateCompanyStrategicInsightsAsync();

        Assert.Equal("Company", result.Level);
        Assert.Equal("Sprint health", result.Title);
        Assert.Equal("Delivery is on track", result.Summary);
        Assert.Equal(3, result.KeyFindings.Count);
        Assert.Equal("Low", result.RiskLevel);
        Assert.True(result.WasModelGenerated);
        Assert.Equal(1, provider.Calls);
    }

    [Fact]
    public async Task CachedInsight_IsNotServedToAnotherSquad()
    {
        using var sharedCache = new MemoryIdempotencyStore();
        var (squadA, _, _) = Create(cache: sharedCache, teamId: Guid.NewGuid(), providerReplies: () => GoodInsight);
        var (squadB, squadBProvider, _) = Create(
            cache: sharedCache,
            teamId: Guid.NewGuid(),
            providerReplies: () => GoodInsight.Replace("Sprint health", "Squad B health", StringComparison.Ordinal));

        await squadA.GenerateCompanyStrategicInsightsAsync();
        var result = await squadB.GenerateCompanyStrategicInsightsAsync();

        Assert.Equal("Squad B health", result.Title);
        Assert.Equal(1, squadBProvider.Calls);
    }

    [Fact]
    public async Task InventedFigure_IsDiscarded_AndRuleBasedAnalysisIsMarkedAsSuch()
    {
        var (service, _, _) = Create(providerReplies: () => GoodInsight.Replace("30 points", "45 points", StringComparison.Ordinal));

        var result = await service.GenerateCompanyStrategicInsightsAsync();

        Assert.NotEqual("Sprint health", result.Title);
        Assert.False(result.WasModelGenerated);
    }

    [Fact]
    public async Task Insight_IsCached_SecondCallSkipsModel()
    {
        var (service, provider, _) = Create(providerReplies: () => GoodInsight);

        var first = await service.GenerateProjectSprintInsightsAsync(Guid.Empty);
        var second = await service.GenerateProjectSprintInsightsAsync(Guid.Empty);

        Assert.Equal(first.Title, second.Title);
        Assert.Equal(1, provider.Calls);
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("{ broken json")]
    [InlineData("""{"summary":"x","keyFindings":[],"recommendations":["a"]}""")]
    [InlineData("")]
    public async Task UnusableReply_FailsOverToNextProvider(string badReply)
    {
        var (service, provider, _) = Create(providerReplies: [() => badReply, () => GoodInsight]);

        var result = await service.GenerateProjectSprintInsightsAsync(Guid.NewGuid());

        Assert.Equal("Sprint health", result.Title);
        Assert.Equal(2, provider.Calls);
    }

    [Fact]
    public async Task LowQualityReply_IsDiscarded_AndDeterministicServed()
    {
        const string vague = """{"summary":"ok","keyFindings":["fine"],"recommendations":["do"],"riskLevel":"High"}""";
        var (service, _, _) = Create(providerReplies: () => vague);

        var result = await service.GenerateCompanyStrategicInsightsAsync();

        Assert.NotEqual("ok", result.Summary);
    }

    [Fact]
    public async Task EvaluationDisabled_AcceptsAnyUsableReply_WithDefaultTitle()
    {
        const string vague = """{"summary":"ok","keyFindings":["fine"],"recommendations":["do"],"riskLevel":"Critical!"}""";
        var (service, _, _) = Create(
            configuration: new AgentConfiguration { EnableEvaluation = false },
            providerReplies: () => vague);

        var result = await service.GenerateCompanyStrategicInsightsAsync();

        Assert.Equal("Company delivery analysis", result.Title);
        Assert.Equal("Critical", result.RiskLevel);
    }

    [Theory]
    [InlineData("high-ish", "High")]
    [InlineData("MEDIUM", "Medium")]
    [InlineData("whatever", "Unknown")]
    [InlineData(null, "Unknown")]
    public async Task RiskLevel_IsNormalised(string? risk, string expected)
    {
        var riskJson = risk is null ? "null" : $"\"{risk}\"";
        var reply = $$"""{"summary":"s","keyFindings":["a"],"recommendations":["b"],"riskLevel":{{riskJson}}}""";
        var (service, _, _) = Create(
            configuration: new AgentConfiguration { EnableEvaluation = false },
            providerReplies: () => reply);

        Assert.Equal(expected, (await service.GenerateCompanyStrategicInsightsAsync()).RiskLevel);
    }

    [Fact]
    public async Task QuotaFailure_LatchesBudget_AndFailsOver()
    {
        var (service, provider, budgets) = Create(providerReplies:
        [
            () => throw new InvalidOperationException("HTTP 429 Too Many Requests"),
            () => GoodInsight
        ]);

        var result = await service.GenerateCompanyStrategicInsightsAsync();

        Assert.Equal("Sprint health", result.Title);
        Assert.False(budgets.TryReserve("provider-0"));

        // The healthy provider keeps serving, and the paused one is not called again.
        var next = await service.GenerateProjectSprintInsightsAsync(Guid.NewGuid());
        Assert.True(next.WasModelGenerated);
        Assert.Equal(3, provider.Calls);
    }

    [Fact]
    public async Task AllProvidersFail_ServesDeterministicAnalysis()
    {
        var (service, _, _) = Create(providerReplies: () => throw new HttpRequestException("down"));

        var result = await service.GenerateCompanyStrategicInsightsAsync();

        Assert.Equal("Company", result.Level);
        Assert.False(string.IsNullOrWhiteSpace(result.Summary));
    }

    [Fact]
    public async Task BudgetSpent_SkipsModel()
    {
        var (service, provider, _) = Create(dailyLimit: 0, providerReplies: () => GoodInsight);

        await service.GenerateCompanyStrategicInsightsAsync();

        Assert.Equal(0, provider.Calls);
    }

    [Fact]
    public async Task MissingFallbackGenerator_ReturnsHonestEmptyResult()
    {
        var (service, _, _) = Create(live: false, generators: []);

        var result = await service.GenerateCompanyStrategicInsightsAsync();

        Assert.Equal("Analysis unavailable", result.Title);
        Assert.Equal("Unknown", result.RiskLevel);
    }

    [Fact]
    public async Task Cancellation_Propagates()
    {
        using var cancellation = new CancellationTokenSource();
        var (service, _, _) = Create(providerReplies: () =>
        {
            cancellation.Cancel();
            throw new OperationCanceledException(cancellation.Token);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.GenerateCompanyStrategicInsightsAsync(cancellation.Token));
    }

    [Fact]
    public async Task Chat_BlankPrompt_ReturnsGuidance()
    {
        var (service, provider, _) = Create(providerReplies: () => "x");

        var response = await service.ProcessCopilotChatAsync(new CopilotChatRequest("  "));

        Assert.Contains("Ask me about", response.Answer);
        Assert.Equal(3, response.SuggestedFollowUps.Count);
        Assert.Equal(0, provider.Calls);
    }

    [Fact]
    public async Task Chat_NoInference_SaysUnavailable()
    {
        var (service, _, _) = Create(live: false);

        var response = await service.ProcessCopilotChatAsync(new CopilotChatRequest("How are we doing?"));

        Assert.Contains("unavailable", response.Answer);
    }

    [Fact]
    public async Task Chat_SkipsEmptyAndFailingProviders_ThenAnswers()
    {
        var (service, provider, _) = Create(providerReplies:
        [
            () => "   ",
            () => throw new InvalidOperationException("rate limit"),
            () => " Two blockers are open. "
        ]);

        var response = await service.ProcessCopilotChatAsync(new CopilotChatRequest("Blockers?"));

        Assert.Equal("Two blockers are open.", response.Answer);
        Assert.Equal(3, provider.Calls);
        Assert.Equal(3, provider.LastToolCount);
    }

    [Fact]
    public async Task Chat_AllProvidersFail_SaysTryAgain()
    {
        var (service, _, _) = Create(providerReplies: () => throw new HttpRequestException("down"));

        var response = await service.ProcessCopilotChatAsync(new CopilotChatRequest("Blockers?"));

        Assert.Contains("try again", response.Answer);
    }

    [Fact]
    public async Task Chat_WithTheDailyAllowanceSpent_SaysUnavailable()
    {
        var (service, provider, _) = Create(dailyLimit: 0, providerReplies: () => "answer");

        Assert.NotEmpty((await service.ProcessCopilotChatAsync(new CopilotChatRequest("How are we doing?"))).Answer);
        Assert.Equal(0, provider.Calls);
    }

    [Fact]
    public async Task BrokenJsonReply_ServesDeterministicAnalysis()
    {
        var (service, _, _) = Create(providerReplies: () => "{ broken }");

        Assert.False((await service.GenerateCompanyStrategicInsightsAsync()).WasModelGenerated);
    }

    [Fact]
    public async Task Chat_Cancellation_Propagates()
    {
        using var cancellation = new CancellationTokenSource();
        var (service, _, _) = Create(providerReplies: () =>
        {
            cancellation.Cancel();
            throw new OperationCanceledException(cancellation.Token);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.ProcessCopilotChatAsync(new CopilotChatRequest("Blockers?"), cancellation.Token));
    }

    private sealed class ScriptedProvider(bool live, Func<string>[] replies) : IAgentProvider
    {
        public int Calls { get; private set; }
        public int LastToolCount { get; private set; }

        public bool IsLiveInferenceAvailable => live;

        public IReadOnlyList<ProvisionedAgent> BuildAgentChain(string instructions, string agentName, IReadOnlyList<AITool>? tools = null)
        {
            LastToolCount = tools?.Count ?? 0;
            return [.. replies.Select((reply, index) => new ProvisionedAgent(
                $"provider-{index}",
                new ChatClientAgent(new ScriptedChatClient(() => { Calls++; return reply(); }), instructions, agentName)))];
        }
    }

    private sealed class ScriptedChatClient(Func<string> reply) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, reply())));

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, reply());
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    /// <summary>Returns the figures <see cref="GoodInsight"/> quotes, so it passes the grounding check.</summary>
    private sealed class FixedRetriever : IDeliveryMetricsRetriever
    {
        private static InsightContext Metrics() => new()
        {
            MemberName = "Anna",
            SprintName = "S1",
            TotalStoryPoints = 30,
            CommittedPoints = 30,
            DeliveredPoints = 30,
            AvgReviewLatencyHours = 4,
            ActiveBlockers = 4,
            ConfidenceScore = 8,
            TotalWorkItems = 10,
            CompletedItems = 8
        };

        public Task<InsightContext> BuildMemberContextAsync(Guid memberId, CancellationToken cancellationToken = default) => Task.FromResult(Metrics());
        public Task<InsightContext> BuildSprintContextAsync(Guid sprintId, CancellationToken cancellationToken = default) => Task.FromResult(Metrics());
        public Task<InsightContext> BuildPortfolioContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(Metrics());
        public Task<InsightContext?> BuildActiveSprintContextAsync(CancellationToken cancellationToken = default) => Task.FromResult<InsightContext?>(null);
        public Task<IReadOnlyList<BlockerSummary>> GetOpenBlockersAsync(int maximumResults, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<BlockerSummary>>([]);
        public Task<IReadOnlyList<string>> GetMemberNamesAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<string>>(["Anna"]);
    }
}

public class OpenAiCompatibleAgentProviderTests
{
    [Fact]
    public void NoKeys_MeansNoLiveInference()
    {
        var configuration = new AgentConfiguration
        {
            Providers = [new AiProviderOptions { Name = "groq", Endpoint = "https://x/v1", Model = "m", ApiKeyEnvironmentVariable = "SP_TEST_ABSENT_KEY" }]
        };

        using var provider = new OpenAiCompatibleAgentProvider(configuration, NullLoggerFactory.Instance);

        Assert.False(provider.IsLiveInferenceAvailable);
        Assert.Empty(provider.BuildAgentChain("i", "a"));
    }

    [Fact]
    public void ConfiguredKeys_BuildAgentsInOrder_SkippingIncompleteProviders()
    {
        Environment.SetEnvironmentVariable("SP_TEST_KEY_A", "key-a");
        Environment.SetEnvironmentVariable("SP_TEST_KEY_B", "key-b");
        try
        {
            var configuration = new AgentConfiguration
            {
                Providers =
                [
                    new AiProviderOptions { Name = "groq", Endpoint = "https://groq.example/v1", Model = "llama", ApiKeyEnvironmentVariable = "SP_TEST_KEY_A" },
                    new AiProviderOptions { Name = "no-model", Endpoint = "https://x/v1", Model = "", ApiKeyEnvironmentVariable = "SP_TEST_KEY_A" },
                    new AiProviderOptions { Name = "no-endpoint", Endpoint = "", Model = "m", ApiKeyEnvironmentVariable = "SP_TEST_KEY_A" },
                    new AiProviderOptions { Name = "no-variable", Endpoint = "https://x/v1", Model = "m", ApiKeyEnvironmentVariable = "" },
                    new AiProviderOptions { Name = "gemini", Endpoint = "https://gemini.example/v1", Model = "flash", ApiKeyEnvironmentVariable = "SP_TEST_KEY_B" }
                ]
            };

            using var provider = new OpenAiCompatibleAgentProvider(configuration, NullLoggerFactory.Instance);

            Assert.True(provider.IsLiveInferenceAvailable);
            Assert.Equal(["groq", "gemini"], provider.BuildAgentChain("i", "a").Select(agent => agent.ProviderName));
            Assert.Equal(2, provider.BuildAgentChain("i", "a", [AIFunctionFactory.Create(() => "x", "t")]).Count);
            Assert.True(configuration.Providers[0].IsConfigured);
            Assert.False(configuration.Providers[3].IsConfigured);
            Assert.Null(configuration.Providers[3].ReadApiKey());
        }
        finally
        {
            Environment.SetEnvironmentVariable("SP_TEST_KEY_A", null);
            Environment.SetEnvironmentVariable("SP_TEST_KEY_B", null);
        }
    }
}
