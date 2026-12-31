namespace ScrumPulse.AI.Services;

using Microsoft.Extensions.Logging;
using ScrumPulse.AI.Configuration;
using ScrumPulse.AI.Orchestration;
using ScrumPulse.AI.Prompt;
using ScrumPulse.AI.Retrieval;
using ScrumPulse.AI.Strategies;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Services;

/// <summary>The AI coach. Collects the figures, has them analysed and remembers the result for a while.</summary>
public sealed class MicrosoftAgentService(
    IDeliveryMetricsRetriever metricsRetriever,
    IIdempotencyStore responseCache,
    ITenantContext tenantContext,
    AgentConfiguration configuration,
    InsightWorkflow workflow,
    DeliveryAssistant assistant,
    ILogger<MicrosoftAgentService> logger) : IAiAgentService
{
    private readonly InsightPromptBuilder _promptBuilder = new(configuration);

    /// <summary>Always rule-based. Figures about one person are personal data and never go to a provider.</summary>
    public Task<AiSuggestionResponse> GenerateIndividualCoachingAsync(
        Guid memberId,
        CancellationToken cancellationToken = default) =>
        GenerateInsightAsync(
            insightKey: $"individual:{memberId}",
            level: InsightLevels.Individual,
            analysisScope: "one engineer's delivery and wellbeing signals",
            buildContext: cancellation => metricsRetriever.BuildMemberContextAsync(memberId, cancellation),
            buildPrompt: null,
            cancellationToken);

    /// <inheritdoc />
    public Task<AiSuggestionResponse> GenerateProjectSprintInsightsAsync(
        Guid sprintId,
        CancellationToken cancellationToken = default) =>
        GenerateInsightAsync(
            insightKey: $"sprint:{sprintId}",
            level: InsightLevels.Project,
            analysisScope: "a single sprint in flight",
            buildContext: cancellation => metricsRetriever.BuildSprintContextAsync(sprintId, cancellation),
            buildPrompt: _promptBuilder.BuildSprintPrompt,
            cancellationToken);

    /// <inheritdoc />
    public Task<AiSuggestionResponse> GenerateCompanyStrategicInsightsAsync(CancellationToken cancellationToken = default) =>
        GenerateInsightAsync(
            insightKey: "portfolio",
            level: InsightLevels.Company,
            analysisScope: "delivery trends across every sprint this squad has run",
            buildContext: metricsRetriever.BuildPortfolioContextAsync,
            buildPrompt: _promptBuilder.BuildPortfolioPrompt,
            cancellationToken);

    /// <inheritdoc />
    public Task<CopilotChatResponse> ProcessCopilotChatAsync(CopilotChatRequest request, CancellationToken cancellationToken = default) =>
        assistant.AnswerAsync(request.Prompt, cancellationToken);

    /// <summary>Without a prompt builder the insight stays rule-based.</summary>
    private async Task<AiSuggestionResponse> GenerateInsightAsync(
        string insightKey,
        string level,
        string analysisScope,
        Func<CancellationToken, Task<InsightContext>> buildContext,
        Func<InsightContext, string>? buildPrompt,
        CancellationToken cancellationToken)
    {
        // Shared by all squads, so the squad is part of the key.
        var cacheKey = $"ai:team:{tenantContext.CurrentTeamId?.ToString() ?? "none"}:{insightKey}";

        if (await responseCache.GetResponseAsync<AiSuggestionResponse>(cacheKey, cancellationToken) is { } cached)
        {
            logger.LogDebug("Serving cached {Level} insight for {CacheKey}", level, cacheKey);
            return cached;
        }

        var context = await buildContext(cancellationToken);
        var prompt = buildPrompt is null ? null : await RedactAsync(buildPrompt(context), cancellationToken);
        var response = await workflow.RunAsync(new InsightTask(level, analysisScope, context, prompt), cancellationToken);

        await responseCache.SaveResponseAsync(cacheKey, response, configuration.CacheTtl, cancellationToken);
        return response;
    }

    /// <summary>Sprint names are free text and can contain names.</summary>
    private async Task<string> RedactAsync(string prompt, CancellationToken cancellationToken) =>
        new PersonalDataRedactor(await metricsRetriever.GetMemberNamesAsync(cancellationToken), tenantContext.CurrentUser).Redact(prompt);
}

public static class InsightLevels
{
    public const string Individual = "Individual";
    public const string Project = "Project";
    public const string Company = "Company";
}
