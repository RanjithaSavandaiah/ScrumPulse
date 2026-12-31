namespace ScrumPulse.AI.Providers;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

/// <summary>Creates agents for the configured providers.</summary>
public interface IAgentProvider
{
    /// <summary>False when no provider has an API key. The rule-based analysis is used then.</summary>
    bool IsLiveInferenceAvailable { get; }

    /// <summary>Agents that answer once, in the form of <typeparamref name="TAnswer"/>. One per provider, in the order they should be tried.</summary>
    IReadOnlyList<ProvisionedAgent> CreateWriters<TAnswer>(string instructions, string agentName);

    /// <summary>Agents that look things up with the tools before they answer.</summary>
    /// <param name="clean">Removes personal data. Everything a tool returns goes through it before the model gets it.</param>
    IReadOnlyList<ProvisionedAgent> CreateAssistants(string instructions, string agentName, IReadOnlyList<AITool> tools, Func<string, string> clean);
}

/// <summary>An agent together with the provider that backs it, so failures can name a culprit.</summary>
public sealed record ProvisionedAgent(string ProviderName, AIAgent Agent);
