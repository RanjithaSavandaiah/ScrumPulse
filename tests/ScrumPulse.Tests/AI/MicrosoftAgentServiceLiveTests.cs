namespace ScrumPulse.Tests.AI;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.AI.Agents;
using ScrumPulse.AI.Configuration;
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

    private static (MicrosoftAgentService Service, ScriptedAgentProvider Provider) Create(params Func<string>[] replies)
    {
        var provider = new ScriptedAgentProvider(replies);
        return (Create(provider), provider);
    }

    private static MicrosoftAgentService Create(
        ScriptedAgentProvider provider,
        AgentConfiguration? configuration = null,
        IEnumerable<IInsightGenerator>? generators = null,
        MemoryIdempotencyStore? cache = null,
        Guid? teamId = null) =>
        AiTestHarness.CreateService(new FixedRetriever(), provider, configuration, cache, generators, new TenantContext { CurrentTeamId = teamId });

    [Fact]
    public async Task Insight_FromHealthyProvider_IsParsedAndNormalised()
    {
        var (service, provider) = Create(() => GoodInsight);

        var result = await service.GenerateCompanyStrategicInsightsAsync();

        Assert.Equal("Company", result.Level);
        Assert.Equal("Sprint health", result.Title);
        Assert.Equal("Delivery is on track", result.Summary);
        Assert.Equal(3, result.KeyFindings.Count);
        Assert.Equal("Low", result.RiskLevel);
        Assert.True(result.WasModelGenerated);
        Assert.Single(provider.Requests);
    }

    [Fact]
    public async Task CachedInsight_IsNotServedToAnotherSquad()
    {
        using var sharedCache = new MemoryIdempotencyStore();
        var squadA = Create(new ScriptedAgentProvider(() => GoodInsight), cache: sharedCache, teamId: Guid.NewGuid());
        var squadBProvider = new ScriptedAgentProvider(() => GoodInsight.Replace("Sprint health", "Squad B health", StringComparison.Ordinal));
        var squadB = Create(squadBProvider, cache: sharedCache, teamId: Guid.NewGuid());

        await squadA.GenerateCompanyStrategicInsightsAsync();
        var result = await squadB.GenerateCompanyStrategicInsightsAsync();

        Assert.Equal("Squad B health", result.Title);
        Assert.Single(squadBProvider.Requests);
    }

    [Fact]
    public async Task InventedFigure_IsDiscarded_AndRuleBasedAnalysisIsMarkedAsSuch()
    {
        var (service, _) = Create(() => GoodInsight.Replace("30 points", "45 points", StringComparison.Ordinal));

        var result = await service.GenerateCompanyStrategicInsightsAsync();

        Assert.NotEqual("Sprint health", result.Title);
        Assert.False(result.WasModelGenerated);
    }

    [Fact]
    public async Task Insight_IsCached_SecondCallSkipsModel()
    {
        var (service, provider) = Create(() => GoodInsight);

        var first = await service.GenerateProjectSprintInsightsAsync(Guid.Empty);
        var second = await service.GenerateProjectSprintInsightsAsync(Guid.Empty);

        Assert.Equal(first.Title, second.Title);
        Assert.Single(provider.Requests);
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("{ broken json")]
    [InlineData("""{"summary":"x","keyFindings":[],"recommendations":["a"]}""")]
    [InlineData("")]
    public async Task UnusableReply_FailsOverToNextProvider(string badReply)
    {
        var (service, provider) = Create(() => badReply, () => GoodInsight);

        var result = await service.GenerateProjectSprintInsightsAsync(Guid.NewGuid());

        Assert.Equal("Sprint health", result.Title);
        Assert.Equal(2, provider.Requests.Count);
    }

    [Fact]
    public async Task LowQualityReply_IsDiscarded_AndDeterministicServed()
    {
        const string vague = """{"summary":"ok","keyFindings":["fine"],"recommendations":["do"],"riskLevel":"High"}""";
        var (service, _) = Create(() => vague);

        var result = await service.GenerateCompanyStrategicInsightsAsync();

        Assert.NotEqual("ok", result.Summary);
    }

    [Fact]
    public async Task EvaluationDisabled_AcceptsAnyUsableReply_WithDefaultTitle()
    {
        const string vague = """{"summary":"ok","keyFindings":["fine"],"recommendations":["do"],"riskLevel":"Critical!"}""";
        var service = Create(new ScriptedAgentProvider(() => vague), new AgentConfiguration { EnableEvaluation = false });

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
        var service = Create(new ScriptedAgentProvider(() => reply), new AgentConfiguration { EnableEvaluation = false });

        Assert.Equal(expected, (await service.GenerateCompanyStrategicInsightsAsync()).RiskLevel);
    }

    [Fact]
    public async Task QuotaFailure_LatchesBudget_AndFailsOver()
    {
        var (service, provider) = Create(() => throw new ProviderError(429), () => GoodInsight);

        var result = await service.GenerateCompanyStrategicInsightsAsync();

        Assert.Equal("Sprint health", result.Title);
        Assert.False(provider.Budgets.TryReserve("Groq"));

        // The healthy provider keeps serving, and the paused one is not called again.
        var next = await service.GenerateProjectSprintInsightsAsync(Guid.NewGuid());
        Assert.True(next.WasModelGenerated);
        Assert.Equal(3, provider.Requests.Count);
    }

    [Fact]
    public async Task AllProvidersFail_ServesDeterministicAnalysis()
    {
        var (service, _) = Create(() => throw new HttpRequestException("down"));

        var result = await service.GenerateCompanyStrategicInsightsAsync();

        Assert.Equal("Company", result.Level);
        Assert.False(string.IsNullOrWhiteSpace(result.Summary));
    }

    [Fact]
    public async Task BudgetSpent_SkipsModel()
    {
        var provider = new ScriptedAgentProvider(dailyLimit: 0, _ => new ChatMessage(ChatRole.Assistant, GoodInsight));
        var service = Create(provider);

        await service.GenerateCompanyStrategicInsightsAsync();

        Assert.Empty(provider.Requests);
    }

    [Fact]
    public async Task MissingFallbackGenerator_ReturnsHonestEmptyResult()
    {
        var service = Create(new ScriptedAgentProvider(), generators: []);

        var result = await service.GenerateCompanyStrategicInsightsAsync();

        Assert.Equal("Analysis unavailable", result.Title);
        Assert.Equal("Unknown", result.RiskLevel);
    }

    [Fact]
    public async Task Cancellation_Propagates()
    {
        using var cancellation = new CancellationTokenSource();
        var (service, _) = Create(() =>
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
        var (service, provider) = Create(() => "x");

        var response = await service.ProcessCopilotChatAsync(new CopilotChatRequest("  "));

        Assert.Contains("Ask me about", response.Answer);
        Assert.Equal(3, response.SuggestedFollowUps.Count);
        Assert.Empty(provider.Requests);
    }

    [Fact]
    public async Task Chat_NoInference_SaysUnavailable()
    {
        var (service, _) = Create();

        var response = await service.ProcessCopilotChatAsync(new CopilotChatRequest("How are we doing?"));

        Assert.Contains("unavailable", response.Answer);
    }

    [Fact]
    public async Task Chat_SkipsEmptyAndFailingProviders_ThenAnswers()
    {
        var (service, provider) = Create(
            () => "   ",
            () => throw new HttpRequestException("down"),
            () => " Two blockers are open. ");

        var response = await service.ProcessCopilotChatAsync(new CopilotChatRequest("Blockers?"));

        Assert.Equal("Two blockers are open.", response.Answer);
        Assert.Equal(3, provider.Requests.Count);

        // Only our own tools. The harness could add files, the web and more.
        Assert.Equal(
            ["get_active_sprint_status", "get_delivery_trends", "get_open_blockers", "load_skill"],
            provider.Requests[^1].Options!.Tools!.Select(tool => tool.Name).Order());
    }

    [Fact]
    public async Task Chat_AllProvidersFail_SaysTryAgain()
    {
        var (service, _) = Create(() => throw new HttpRequestException("down"));

        var response = await service.ProcessCopilotChatAsync(new CopilotChatRequest("Blockers?"));

        Assert.Contains("try again", response.Answer);
    }

    [Fact]
    public async Task Chat_WithTheDailyAllowanceSpent_SaysUnavailable()
    {
        var provider = new ScriptedAgentProvider(dailyLimit: 0, _ => new ChatMessage(ChatRole.Assistant, "answer"));
        var service = Create(provider);

        Assert.Contains("unavailable", (await service.ProcessCopilotChatAsync(new CopilotChatRequest("How are we doing?"))).Answer);
        Assert.Empty(provider.Requests);
    }

    [Fact]
    public async Task BrokenJsonReply_ServesDeterministicAnalysis()
    {
        var (service, _) = Create(() => "{ broken }");

        Assert.False((await service.GenerateCompanyStrategicInsightsAsync()).WasModelGenerated);
    }

    [Fact]
    public async Task Chat_Cancellation_Propagates()
    {
        using var cancellation = new CancellationTokenSource();
        var (service, _) = Create(() =>
        {
            cancellation.Cancel();
            throw new OperationCanceledException(cancellation.Token);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.ProcessCopilotChatAsync(new CopilotChatRequest("Blockers?"), cancellation.Token));
    }

    [Fact]
    public async Task Chat_AnswersWithFiguresItLookedUp_AndCountsEveryRequest()
    {
        var provider = new ScriptedAgentProvider(dailyLimit: 2, request => request.HasToolResult
            ? new ChatMessage(ChatRole.Assistant, "The squad has delivered 30 points.")
            : ModelRequest.CallTool("get_delivery_trends"));

        var response = await Create(provider).ProcessCopilotChatAsync(new CopilotChatRequest("How much did we deliver?"));

        Assert.Equal("The squad has delivered 30 points.", response.Answer);
        Assert.False(provider.Budgets.TryReserve("Groq"));
    }

    [Fact]
    public async Task Chat_DoesNotPassOnFiguresNobodyLookedUp()
    {
        const string invented = "The squad has delivered 57 points.";

        var (onlyInventing, _) = Create(() => invented);
        Assert.Contains("could not back up", (await onlyInventing.ProcessCopilotChatAsync(new CopilotChatRequest("How much did we deliver?"))).Answer);

        var (second, _) = Create(() => invented, () => "I do not have that figure.");
        Assert.Equal("I do not have that figure.", (await second.ProcessCopilotChatAsync(new CopilotChatRequest("How much did we deliver?"))).Answer);

        // A figure from the question may be repeated.
        var (repeating, _) = Create(() => invented);
        Assert.Equal(invented, (await repeating.ProcessCopilotChatAsync(new CopilotChatRequest("Did we deliver 57 points?"))).Answer);
    }

    [Fact]
    public async Task Chat_StopsAModelThatKeepsCallingTools()
    {
        var provider = new ScriptedAgentProvider(dailyLimit: 50, _ => ModelRequest.CallTool("get_open_blockers"));

        await Create(provider).ProcessCopilotChatAsync(new CopilotChatRequest("Blockers?"));

        Assert.InRange(provider.Requests.Count, 1, new AgentConfiguration().MaxToolRounds + 1);
    }

    [Fact]
    public async Task Writers_AreGivenTheConfiguredLimits()
    {
        var (service, provider) = Create(() => GoodInsight);

        await service.GenerateCompanyStrategicInsightsAsync();

        var options = Assert.Single(provider.Requests).Options!;
        var configuration = new AgentConfiguration();
        Assert.Equal(
            (configuration.Temperature, configuration.MaxResponseTokens, nameof(GeneratedInsight), ReasoningEffort.Low),
            (options.Temperature!.Value, options.MaxOutputTokens!.Value, ((ChatResponseFormatJson)options.ResponseFormat!).SchemaName, options.Reasoning!.Effort!.Value));
    }

    [Fact]
    public async Task AFaultInTheWorkflow_StillGivesTheRuleBasedAnalysis()
    {
        var service = Create(new ScriptedAgentProvider(), generators: [new FailsOnceGenerator()]);

        Assert.Equal("Second try", (await service.GenerateCompanyStrategicInsightsAsync()).Title);
    }

    private sealed class FailsOnceGenerator : IInsightGenerator
    {
        private bool _hasFailed;

        public string Level => InsightLevels.Company;

        public AiSuggestionResponse Generate(InsightContext context)
        {
            if (_hasFailed) return new AiSuggestionResponse(Level, "Second try", "s", [], [], "Low", DateTime.UtcNow);

            _hasFailed = true;
            throw new InvalidOperationException("broken");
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
    private static OpenAiCompatibleAgentProvider Create(AgentConfiguration configuration) => new(
        configuration,
        new ProviderRequestBudgets(configuration.Providers, TimeProvider.System, NullLoggerFactory.Instance),
        new AgentFactory(configuration, NullLoggerFactory.Instance),
        NullLoggerFactory.Instance);

    [Fact]
    public void NoKeys_MeansNoLiveInference()
    {
        using var provider = Create(new AgentConfiguration
        {
            Providers = [new AiProviderOptions { Name = "groq", Endpoint = "https://x/v1", Model = "m", ApiKeyEnvironmentVariable = "SP_TEST_ABSENT_KEY" }]
        });

        Assert.False(provider.IsLiveInferenceAvailable);
        Assert.Empty(provider.CreateWriters<GeneratedInsight>("i", "a"));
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

            using var provider = Create(configuration);

            Assert.True(provider.IsLiveInferenceAvailable);
            Assert.Equal(["groq", "gemini"], provider.CreateWriters<GeneratedInsight>("i", "a").Select(agent => agent.ProviderName));
            Assert.Equal(2, provider.CreateAssistants("i", "a", [AIFunctionFactory.Create(() => "x", "t")], text => text).Count);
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

    [Fact]
    public void Model_CanBeReplacedWithoutANewRelease()
    {
        const string variable = "SP_TEST_MODEL";
        var options = new AiProviderOptions { Model = "built-in", ModelEnvironmentVariable = variable };
        Assert.Equal("built-in", options.ReadModel());

        Environment.SetEnvironmentVariable(variable, " newer ");
        try
        {
            Assert.Equal("newer", options.ReadModel());
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }
    }
}

public class BudgetedChatClientTests
{
    [Theory]
    [InlineData(429, "60", false)]
    [InlineData(429, null, false)]
    [InlineData(500, null, true)]
    public async Task OnlyAUsedUpLimitPausesTheProvider(int status, string? retryAfter, bool canStillBeAsked)
    {
        var provider = new ScriptedAgentProvider(() => throw new ProviderError(status, retryAfter));

        await Assert.ThrowsAnyAsync<Exception>(() => provider.CreateWriters<GeneratedInsight>("i", "a")[0].Agent.RunAsync("hello"));

        Assert.Equal(canStillBeAsked, provider.Budgets.TryReserve("Groq"));
    }

    [Fact]
    public async Task Streaming_CountsToo()
    {
        var budgets = new ProviderRequestBudgets([new AiProviderOptions { Name = "Groq", DailyRequestBudget = 1 }], TimeProvider.System, NullLoggerFactory.Instance);
        using var client = new BudgetedChatClient(new EmptyChatClient(), "Groq", budgets);

        Assert.Empty(await client.GetStreamingResponseAsync("hello").ToListAsync());
        Assert.Throws<ProviderOverLimitException>(() => client.GetStreamingResponseAsync("hello"));
    }

    private sealed class EmptyChatClient : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ChatResponse());

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            AsyncEnumerable.Empty<ChatResponseUpdate>();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
