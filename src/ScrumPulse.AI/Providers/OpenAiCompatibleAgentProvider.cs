namespace ScrumPulse.AI.Providers;

using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using OpenAI;
using ScrumPulse.AI.Configuration;

/// <summary>
/// Creates agents for providers with an OpenAI-compatible API, such as Groq and Gemini. Clients are created
/// once and reused.
/// </summary>
public sealed class OpenAiCompatibleAgentProvider : IAgentProvider, IDisposable
{
    private readonly IReadOnlyList<ConfiguredProvider> _providers;
    /// <summary>A person is waiting, and another provider or the rules can answer too.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private readonly AgentFactory _factory;
    private readonly ILogger<OpenAiCompatibleAgentProvider> _logger;

    public OpenAiCompatibleAgentProvider(
        AgentConfiguration configuration,
        ProviderRequestBudgets budgets,
        AgentFactory factory,
        ILoggerFactory loggerFactory)
    {
        _factory = factory;
        _logger = loggerFactory.CreateLogger<OpenAiCompatibleAgentProvider>();
        _providers = BuildConfiguredProviders(configuration, budgets, loggerFactory);

        if (_providers.Count == 0)
        {
            _logger.LogWarning(
                "No AI provider has an API key configured. The coach will serve its deterministic " +
                "analysis instead of model-generated insight. Set {Variables} to enable inference.",
                string.Join(" or ", configuration.Providers.Select(provider => provider.ApiKeyEnvironmentVariable)));
        }
        else
        {
            _logger.LogInformation(
                "AI inference available through {ProviderCount} provider(s), in order: {Providers}",
                _providers.Count,
                string.Join(" then ", _providers.Select(provider => $"{provider.Name} ({provider.Model})")));
        }
    }

    /// <inheritdoc />
    public bool IsLiveInferenceAvailable => _providers.Count > 0;

    /// <inheritdoc />
    public IReadOnlyList<ProvisionedAgent> CreateWriters<TAnswer>(string instructions, string agentName) =>
        [.. _providers.Select(provider => new ProvisionedAgent(
            provider.Name,
            _factory.CreateWriter<TAnswer>(provider.ChatClient, instructions, agentName)))];

    /// <inheritdoc />
    public IReadOnlyList<ProvisionedAgent> CreateAssistants(string instructions, string agentName, IReadOnlyList<AITool> tools, Func<string, string> clean) =>
        [.. _providers.Select(provider => new ProvisionedAgent(
            provider.Name,
            _factory.CreateAssistant(provider.ChatClient, instructions, agentName, tools, clean)))];

    private static List<ConfiguredProvider> BuildConfiguredProviders(
        AgentConfiguration configuration,
        ProviderRequestBudgets budgets,
        ILoggerFactory loggerFactory)
    {
        List<ConfiguredProvider> configured = [];

        foreach (var options in configuration.Providers)
        {
            var apiKey = options.ReadApiKey();
            var model = options.ReadModel();

            if (string.IsNullOrWhiteSpace(apiKey) ||
                string.IsNullOrWhiteSpace(options.Endpoint) ||
                string.IsNullOrWhiteSpace(model))
            {
                continue;
            }

            var openAiClient = new OpenAIClient(
                new ApiKeyCredential(apiKey),
                new OpenAIClientOptions
                {
                    Endpoint = new Uri(options.Endpoint),
                    NetworkTimeout = Timeout,
                    RetryPolicy = new ClientRetryPolicy(maxRetries: 1)
                });

            var chatClient = openAiClient
                .GetChatClient(model)
                .AsIChatClient()
                .AsBuilder()
                .Use(inner => new BudgetedChatClient(inner, options.Name, budgets))
                .UseLogging(loggerFactory)
                .Build();

            configured.Add(new ConfiguredProvider(options.Name, model, chatClient));
        }

        return configured;
    }

    public void Dispose()
    {
        foreach (var provider in _providers)
        {
            provider.ChatClient.Dispose();
        }
    }

    private sealed record ConfiguredProvider(string Name, string Model, IChatClient ChatClient);
}
