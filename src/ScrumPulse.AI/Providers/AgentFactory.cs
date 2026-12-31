namespace ScrumPulse.AI.Providers;

using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ScrumPulse.AI.Agents;
using ScrumPulse.AI.Configuration;
using ScrumPulse.AI.Telemetry;

/// <summary>
/// How the agents of this application are put together, whatever the provider. Telemetry is added to the agent only:
/// it includes the calls of the model, and adding it to the client as well would count every token twice.
/// </summary>
public sealed class AgentFactory(AgentConfiguration configuration, ILoggerFactory loggerFactory) : IDisposable
{
    private readonly AgentSkillsProvider _skills = CalculationSkills.CreateProvider(loggerFactory);

    public void Dispose() => _skills.Dispose();

    /// <summary>The provider makes the model follow the schema of the answer, so less has to be thrown away.</summary>
    public AIAgent CreateWriter<TAnswer>(IChatClient chatClient, string instructions, string name)
    {
        var options = ModelOptions(instructions);

        options.ResponseFormat = ChatResponseFormat.ForJsonSchema<TAnswer>(JsonSerializerOptions.Web);

        return new ChatClientAgent(chatClient, new ChatClientAgentOptions { Name = name, ChatOptions = options }, loggerFactory)
            .AsBuilder()
            .UseOpenTelemetry(AiTelemetry.SourceName)
            .Build();
    }

    /// <summary>
    /// The harness runs the tools and limits how often. Beyond that it only has our skills, which explain the figures.
    /// Everything else is off: to answer one question, it has no use for files, the web, a memory or plans.
    /// </summary>
    public AIAgent CreateAssistant(IChatClient chatClient, string instructions, string name, IReadOnlyList<AITool> tools, Func<string, string> clean)
    {
        var options = ModelOptions(instructions);
        options.Tools = [.. tools];

        // What the model is offered, whatever the harness or a provider adds. The skills also bring a tool that runs scripts.
        HashSet<string> allowed = [.. tools.Select(tool => tool.Name), AgentSkillsProvider.LoadSkillToolName];
        var limitedClient = chatClient.AsBuilder()
            .ConfigureOptions(request => request.Tools = [.. (request.Tools ?? []).Where(tool => allowed.Contains(tool.Name))])
            .Build();

        var agent = limitedClient.AsHarnessAgent(
            new HarnessAgentOptions
            {
                Name = name,
                // The instructions of the harness are about long tasks with plans and files.
                HarnessInstructions = string.Empty,
                ChatOptions = options,
                MaximumIterationsPerRequest = configuration.MaxToolRounds,
                OpenTelemetrySourceName = AiTelemetry.SourceName,
                DisableFileMemory = true,
                DisableWebSearch = true,
                DisableTodoProvider = true,
                DisableAgentModeProvider = true,
                // The one of the harness looks for skills in the folder of the application.
                DisableAgentSkillsProvider = true,
                AIContextProviders = [_skills]
            },
            loggerFactory);

        // In one place for every tool, also for those that will be added later.
        return agent.AsBuilder()
            .Use(async (_, invocation, next, cancellationToken) => clean($"{await next(invocation, cancellationToken)}"))
            .Build();
    }

    private ChatOptions ModelOptions(string instructions) => new()
    {
        Instructions = instructions,
        Temperature = configuration.Temperature,
        MaxOutputTokens = configuration.MaxResponseTokens,
        // Short answers about given figures. More thinking costs tokens and time, and the figures are checked anyway.
        Reasoning = new ReasoningOptions { Effort = ReasoningEffort.Low }
    };
}
