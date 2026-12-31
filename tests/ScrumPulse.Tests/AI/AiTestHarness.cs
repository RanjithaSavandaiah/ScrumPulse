namespace ScrumPulse.Tests.AI;

using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.AI.Configuration;
using ScrumPulse.AI.Evaluation;
using ScrumPulse.AI.Orchestration;
using ScrumPulse.AI.Providers;
using ScrumPulse.AI.Retrieval;
using ScrumPulse.AI.Services;
using ScrumPulse.AI.Strategies;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Services;

/// <summary>The coach as the application builds it. Only the model is scripted.</summary>
internal static class AiTestHarness
{
    /// <summary>Without a provider, so the analysis is rule-based.</summary>
    internal static MicrosoftAgentService CreateService(AppDbContext dbContext, IIdempotencyStore? responseCache = null) =>
        CreateService(new DeliveryMetricsRetriever(dbContext), new ScriptedAgentProvider(), responseCache: responseCache);

    internal static MicrosoftAgentService CreateService(
        IDeliveryMetricsRetriever retriever,
        ScriptedAgentProvider provider,
        AgentConfiguration? configuration = null,
        IIdempotencyStore? responseCache = null,
        IEnumerable<IInsightGenerator>? generators = null,
        TenantContext? tenantContext = null)
    {
        var settings = configuration ?? new AgentConfiguration();
        var tenant = tenantContext ?? new TenantContext();
        var rules = new RuleBasedAnalysis(
            generators ?? [new IndividualInsightGenerator(), new SprintInsightGenerator(), new CompanyInsightGenerator()],
            NullLogger<RuleBasedAnalysis>.Instance);

        return new MicrosoftAgentService(
            retriever,
            responseCache ?? new MemoryIdempotencyStore(),
            tenant,
            settings,
            new InsightWorkflow(provider, new AiResponseEvaluator(), rules, settings, NullLogger<InsightWorkflow>.Instance),
            new DeliveryAssistant(retriever, provider, tenant, settings, NullLogger<DeliveryAssistant>.Instance),
            NullLogger<MicrosoftAgentService>.Instance);
    }
}

/// <summary>Runs the real agents, limits and tools against scripted models. Named like the real providers, in their order.</summary>
internal sealed class ScriptedAgentProvider : IAgentProvider
{
    private static readonly string[] Names = ["Groq", "Gemini", "Third"];

    private readonly AgentFactory _factory = new(new AgentConfiguration(), NullLoggerFactory.Instance);
    private readonly List<(string Name, IChatClient Client)> _providers;

    public ScriptedAgentProvider(params Func<string>[] replies)
        : this(dailyLimit: 10, [.. replies.Select(reply => (Func<ModelRequest, ChatMessage>)(_ => new ChatMessage(ChatRole.Assistant, reply())))])
    {
    }

    public ScriptedAgentProvider(int dailyLimit, params Func<ModelRequest, ChatMessage>[] replies)
    {
        Budgets = new ProviderRequestBudgets(
            Names.Select(name => new AiProviderOptions { Name = name, DailyRequestBudget = dailyLimit }),
            TimeProvider.System,
            NullLoggerFactory.Instance);
        _providers = [.. replies.Select((reply, index) => (
            Names[index],
            (IChatClient)new BudgetedChatClient(new ScriptedChatClient(Requests, reply), Names[index], Budgets)))];
    }

    public ProviderRequestBudgets Budgets { get; }

    /// <summary>Everything the models were sent.</summary>
    public List<ModelRequest> Requests { get; } = [];

    public bool IsLiveInferenceAvailable => _providers.Count > 0;

    public IReadOnlyList<ProvisionedAgent> CreateWriters<TAnswer>(string instructions, string agentName) =>
        [.. _providers.Select(provider => new ProvisionedAgent(provider.Name, _factory.CreateWriter<TAnswer>(provider.Client, instructions, agentName)))];

    public IReadOnlyList<ProvisionedAgent> CreateAssistants(string instructions, string agentName, IReadOnlyList<AITool> tools, Func<string, string> clean) =>
        [.. _providers.Select(provider => new ProvisionedAgent(provider.Name, _factory.CreateAssistant(provider.Client, instructions, agentName, tools, clean)))];

    private sealed class ScriptedChatClient(List<ModelRequest> requests, Func<ModelRequest, ChatMessage> reply) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            var request = new ModelRequest([.. messages], options);
            requests.Add(request);
            return Task.FromResult(new ChatResponse(reply(request)));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            AsyncEnumerable.Empty<ChatResponseUpdate>();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}

internal sealed record ModelRequest(IReadOnlyList<ChatMessage> Messages, ChatOptions? Options)
{
    /// <summary>Everything in it that can be read, also what the tools returned.</summary>
    public string Text => string.Join('\n', Messages.SelectMany(message => message.Contents).Select(content => content switch
    {
        TextContent text => text.Text,
        FunctionResultContent result => result.Result?.ToString(),
        _ => null
    }));

    public bool HasToolResult => Messages.Any(message => message.Role == ChatRole.Tool);

    public static ChatMessage CallTool(string name) => new(ChatRole.Assistant, [new FunctionCallContent(Guid.NewGuid().ToString(), name)]);
}

/// <summary>The error the OpenAI client throws, with the status of the provider.</summary>
internal sealed class ProviderError(int status, string? retryAfter = null) : ClientResultException(new Answer(status, retryAfter))
{
    private sealed class Answer(int status, string? retryAfter) : PipelineResponse
    {
        public override int Status => status;
        public override string ReasonPhrase => "Error";
        public override Stream? ContentStream { get; set; } = new MemoryStream();
        public override BinaryData Content => BinaryData.FromString(string.Empty);
        protected override PipelineResponseHeaders HeadersCore { get; } = new AnswerHeaders(retryAfter);
        public override BinaryData BufferContent(CancellationToken cancellationToken = default) => Content;
        public override ValueTask<BinaryData> BufferContentAsync(CancellationToken cancellationToken = default) => new(Content);
        public override void Dispose() => ContentStream?.Dispose();
    }

    private sealed class AnswerHeaders(string? retryAfter) : PipelineResponseHeaders
    {
        public override bool TryGetValue(string name, out string? value)
        {
            value = name == "Retry-After" ? retryAfter : null;
            return value is not null;
        }

        public override bool TryGetValues(string name, out IEnumerable<string>? values)
        {
            values = TryGetValue(name, out var value) ? [value!] : null;
            return values is not null;
        }

        public override IEnumerator<KeyValuePair<string, string>> GetEnumerator() => Enumerable.Empty<KeyValuePair<string, string>>().GetEnumerator();
    }
}
