namespace ScrumPulse.AI.Providers;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

/// <summary>Creates agents for the configured providers.</summary>
public interface IAgentProvider
{
    /// <summary>False when no provider has an API key. The rule-based analysis is used then.</summary>
    bool IsLiveInferenceAvailable { get; }

    /// <summary>One agent per configured provider, in the order they should be tried.</summary>
    IReadOnlyList<ProvisionedAgent> BuildAgentChain(
        string instructions,
        string agentName,
        IReadOnlyList<AITool>? tools = null);
}

/// <summary>An agent together with the provider that backs it, so failures can name a culprit.</summary>
/// <param name="ProviderName">Provider serving this agent.</param>
/// <param name="Agent">The agent to run.</param>
public sealed record ProvisionedAgent(string ProviderName, AIAgent Agent);
