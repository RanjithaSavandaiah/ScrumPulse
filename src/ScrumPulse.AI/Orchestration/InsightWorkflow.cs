namespace ScrumPulse.AI.Orchestration;

using System.Diagnostics;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.Logging;
using ScrumPulse.AI.Agents;
using ScrumPulse.AI.Configuration;
using ScrumPulse.AI.Evaluation;
using ScrumPulse.AI.Prompt;
using ScrumPulse.AI.Providers;
using ScrumPulse.AI.Strategies;
using ScrumPulse.AI.Telemetry;
using ScrumPulse.Application.DTOs;

/// <param name="Prompt">Null when nothing may be sent to a provider. The analysis is rule-based then.</param>
public sealed record InsightTask(string Level, string AnalysisScope, InsightContext Context, string? Prompt);

/// <summary>
/// Writes an analysis and checks it before anybody sees it. When it is rejected, the next provider writes one, and after
/// the last one the rules do. ARCHITECTURE.md shows the steps, a test compares them.
/// </summary>
public sealed class InsightWorkflow(
    IAgentProvider agentProvider,
    AiResponseEvaluator evaluator,
    RuleBasedAnalysis rules,
    AgentConfiguration configuration,
    ILogger<InsightWorkflow> logger)
{
    private readonly InsightPromptBuilder _promptBuilder = new(configuration);

    public async Task<AiSuggestionResponse> RunAsync(InsightTask task, CancellationToken cancellationToken = default)
    {
        var writers = task.Prompt is null
            ? []
            : agentProvider.CreateWriters<GeneratedInsight>(_promptBuilder.BuildSystemInstructions(task.AnalysisScope), $"{task.Level} coach");

        await using var run = await InProcessExecution.Lockstep.RunAsync(
            Build(writers),
            new InsightDraft(task),
            cancellationToken: cancellationToken);

        // A cancelled run ends without an output and without an exception.
        cancellationToken.ThrowIfCancellationRequested();

        if (run.OutgoingEvents.OfType<WorkflowOutputEvent>().FirstOrDefault()?.As<AiSuggestionResponse>() is { } answer)
        {
            return answer;
        }

        logger.LogError(
            run.OutgoingEvents.OfType<WorkflowErrorEvent>().FirstOrDefault()?.Exception,
            "The workflow for the {Level} insight ended without an answer.",
            task.Level);

        return rules.Generate(task.Level, task.Context);
    }

    /// <summary>The steps as a Mermaid diagram, for the documentation.</summary>
    public string Draw() => WorkflowVisualizer.ToMermaidString(Build(agentProvider.CreateWriters<GeneratedInsight>(string.Empty, "coach")));

    private Workflow Build(IReadOnlyList<ProvisionedAgent> writers)
    {
        ExecutorBinding publish = new FunctionExecutor<InsightDraft, AiSuggestionResponse>("publish", (draft, _, _) => draft.Answer!);
        ExecutorBinding useRules = new FunctionExecutor<InsightDraft, AiSuggestionResponse>("rules", (draft, _, _) => UseRules(draft.Task));

        // The number keeps the names apart when a provider is configured twice.
        var steps = writers
            .Select((writer, index) => (
                Write: (ExecutorBinding)new FunctionExecutor<InsightDraft, InsightDraft>(
                    $"write {index + 1} {writer.ProviderName}",
                    (draft, _, cancellationToken) => WriteAsync(writer, draft.Task, cancellationToken)),
                Review: (ExecutorBinding)new FunctionExecutor<InsightDraft, InsightDraft>(
                    $"review {index + 1} {writer.ProviderName}",
                    (draft, _, _) => Review(draft))))
            .ToList();

        var builder = new WorkflowBuilder(steps.Count > 0 ? steps[0].Write : useRules)
            .WithName("insight")
            .WithOpenTelemetry(activitySource: AiTelemetry.Source);

        for (var index = 0; index < steps.Count; index++)
        {
            var (write, review) = steps[index];
            var next = index + 1 < steps.Count ? steps[index + 1].Write : useRules;

            builder
                .AddEdge(write, review)
                .AddEdge<InsightDraft>(review, publish, draft => draft!.Answer is not null)
                .AddEdge<InsightDraft>(review, next, draft => draft!.Answer is null);
        }

        return (steps.Count > 0 ? builder.WithOutputFrom(publish, useRules) : builder.WithOutputFrom(useRules)).Build();
    }

    private async ValueTask<InsightDraft> WriteAsync(ProvisionedAgent writer, InsightTask task, CancellationToken cancellationToken)
    {
        try
        {
            var started = Stopwatch.GetTimestamp();
            var response = await writer.Agent.RunAsync(task.Prompt!, cancellationToken: cancellationToken);

            logger.LogInformation(
                "{Provider} wrote the {Level} insight in {ElapsedMs} ms",
                writer.ProviderName,
                task.Level,
                (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);

            return GeneratedInsight.Parse(response.Text) is { } generated
                ? new InsightDraft(task, writer.ProviderName, generated.ToResponse(task.Level))
                : Reject(new InsightDraft(task, writer.ProviderName), AnswerOutcome.Unusable, "it had no usable JSON");
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            ProviderFailures.Report(logger, exception, task.Level, writer.ProviderName);
            return new InsightDraft(task, writer.ProviderName);
        }
    }

    private InsightDraft Review(InsightDraft draft)
    {
        if (draft.Answer is null) return draft;

        if (configuration.EnableEvaluation)
        {
            var evaluation = evaluator.Evaluate(draft.Answer, draft.Task.Prompt!);

            if (evaluation.UngroundedFigures.Count > 0)
            {
                return Reject(draft, AnswerOutcome.InventedFigure, $"these figures are not in the metrics: {string.Join(", ", evaluation.UngroundedFigures)}");
            }

            // The rule-based analysis is better than a vague answer.
            if (evaluation.CompositeScore < configuration.MinQualityScore)
            {
                return Reject(draft, AnswerOutcome.LowScore, $"it scored {evaluation.CompositeScore} of at least {configuration.MinQualityScore}");
            }
        }

        AiTelemetry.RecordAnswer(draft.Task.Level, draft.Provider!, AnswerOutcome.Accepted);
        return draft;
    }

    private InsightDraft Reject(InsightDraft draft, string outcome, string reason)
    {
        logger.LogWarning("The {Level} insight of {Provider} is not used: {Reason}.", draft.Task.Level, draft.Provider, reason);
        AiTelemetry.RecordAnswer(draft.Task.Level, draft.Provider!, outcome);

        return draft with { Answer = null };
    }

    private AiSuggestionResponse UseRules(InsightTask task)
    {
        AiTelemetry.RecordAnswer(task.Level, AiTelemetry.Rules, AnswerOutcome.Accepted);
        return rules.Generate(task.Level, task.Context);
    }

    /// <param name="Answer">Null when it could not be written, or was rejected.</param>
    private sealed record InsightDraft(InsightTask Task, string? Provider = null, AiSuggestionResponse? Answer = null);
}
