namespace ScrumPulse.AI.Providers;

using System.ClientModel;
using Microsoft.Agents.AI;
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
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<OpenAiCompatibleAgentProvider> _logger;

    public OpenAiCompatibleAgentProvider(
        AgentConfiguration configuration,
        ILoggerFactory loggerFactory)
    {
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<OpenAiCompatibleAgentProvider>();
        _providers = BuildConfiguredProviders(configuration, loggerFactory);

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
    public IReadOnlyList<ProvisionedAgent> BuildAgentChain(
        string instructions,
        string agentName,
        IReadOnlyList<AITool>? tools = null)
    {
        // The extension methods for this were renamed several times, the constructor was not.
        return
        [
            .. _providers.Select(provider => new ProvisionedAgent(
                provider.Name,
                new ChatClientAgent(
                    provider.ChatClient,
                    instructions,
                    agentName,
                    null,
                    tools is { Count: > 0 } ? [.. tools] : null,
                    _loggerFactory)))
        ];
    }

    private static List<ConfiguredProvider> BuildConfiguredProviders(
        AgentConfiguration configuration,
        ILoggerFactory loggerFactory)
    {
        List<ConfiguredProvider> configured = [];

        foreach (var options in configuration.Providers)
        {
            var apiKey = options.ReadApiKey();

            if (string.IsNullOrWhiteSpace(apiKey) ||
                string.IsNullOrWhiteSpace(options.Endpoint) ||
                string.IsNullOrWhiteSpace(options.Model))
            {
                continue;
            }

            var openAiClient = new OpenAIClient(
                new ApiKeyCredential(apiKey),
                new OpenAIClientOptions { Endpoint = new Uri(options.Endpoint) });

            // Lets the agent call the delivery tools. The calls are logged.
            var chatClient = openAiClient
                .GetChatClient(options.Model)
                .AsIChatClient()
                .AsBuilder()
                .UseFunctionInvocation(loggerFactory)
                .UseLogging(loggerFactory)
                .Build();

            configured.Add(new ConfiguredProvider(
                options.Name,
                options.Model,
                configuration.Temperature,
                configuration.MaxResponseTokens,
                chatClient));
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

    private sealed record ConfiguredProvider(
        string Name,
        string Model,
        float Temperature,
        int MaxResponseTokens,
        IChatClient ChatClient);
}
