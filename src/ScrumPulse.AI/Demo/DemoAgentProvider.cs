namespace ScrumPulse.AI.Demo;

using Microsoft.Extensions.AI;
using ScrumPulse.AI.Providers;

/// <summary>
/// Stands in for the providers in the demo, so visitors can neither use up the daily requests nor send something to
/// them. The analysis is rule-based, and the chat runs through the real agent with a model that only quotes the tools.
/// </summary>
public sealed class DemoAgentProvider(AgentFactory factory) : IAgentProvider
{
    public bool IsLiveInferenceAvailable => true;

    public IReadOnlyList<ProvisionedAgent> CreateWriters<TAnswer>(string instructions, string agentName) => [];

    public IReadOnlyList<ProvisionedAgent> CreateAssistants(string instructions, string agentName, IReadOnlyList<AITool> tools, Func<string, string> clean) =>
        [new ProvisionedAgent("Demo", factory.CreateAssistant(new DemoChatClient(), instructions, agentName, tools, clean))];
}
