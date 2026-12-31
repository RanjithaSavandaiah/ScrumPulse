namespace ScrumPulse.AI.Services;

using System.Diagnostics;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ScrumPulse.AI.Agents;
using ScrumPulse.AI.Configuration;
using ScrumPulse.AI.Evaluation;
using ScrumPulse.AI.Prompt;
using ScrumPulse.AI.Providers;
using ScrumPulse.AI.Retrieval;
using ScrumPulse.AI.Strategies;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Services;

/// <summary>
/// The AI coach: cache, then metrics, model and quality check. Falls back to the rule-based analysis when a
/// step fails.
/// </summary>
public sealed class MicrosoftAgentService(
    IDeliveryMetricsRetriever metricsRetriever,
    IIdempotencyStore responseCache,
    IAgentProvider agentProvider,
    ProviderRequestBudgets requestBudgets,
    ITenantContext tenantContext,
    AgentConfiguration configuration,
    AiResponseEvaluator evaluator,
    IEnumerable<IInsightGenerator> fallbackGenerators,
    ILogger<MicrosoftAgentService> logger) : IAiAgentService
{
    private static readonly JsonSerializerOptions InsightSerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly AgentConfiguration _configuration = configuration;
    private readonly InsightPromptBuilder _promptBuilder = new(configuration);
    private readonly IReadOnlyDictionary<string, IInsightGenerator> _fallbackGenerators = fallbackGenerators.ToDictionary(
            generator => generator.Level,
            StringComparer.OrdinalIgnoreCase);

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
    public async Task<CopilotChatResponse> ProcessCopilotChatAsync(
        CopilotChatRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt))
        {
            return new CopilotChatResponse(
                "Ask me about sprint risk, cycle times, blockers, or delivery trends.",
                DefaultFollowUps(),
                DateTime.UtcNow);
        }

        if (!agentProvider.IsLiveInferenceAvailable)
        {
            return ChatUnavailable();
        }

        // The assistant looks up what it needs, instead of getting all metrics in the prompt.
        var redactor = await CreateRedactorAsync(cancellationToken);
        var question = redactor.Redact(request.Prompt);
        var tools = DeliveryDataTools.CreateFor(metricsRetriever, redactor);

        var instructions = $"""
            You are {_configuration.Persona} embedded in a delivery tracking tool.

            Answer questions about this squad's sprint using the tools available to you.

            Rules:
            - Call a tool to obtain figures. Never state a metric you have not retrieved.
            - If the tools cannot answer, say so plainly and name what is missing.
            - You hold no data about individual people, and names are replaced with
              "{PersonalDataRedactor.Placeholder}". If asked about a person, say you only cover the squad as a whole.
            - Answer in at most four sentences. No preamble.
            """;

        var agentChain = agentProvider.BuildAgentChain(instructions, "ScrumPulse delivery assistant", tools);
        var anyProviderCalled = false;

        foreach (var provisioned in agentChain)
        {
            if (!requestBudgets.TryReserve(provisioned.ProviderName))
            {
                continue;
            }

            anyProviderCalled = true;

            try
            {
                var stopwatch = Stopwatch.StartNew();
                var response = await provisioned.Agent.RunAsync(question, cancellationToken: cancellationToken);
                stopwatch.Stop();

                var answer = response.Text?.Trim();
                if (string.IsNullOrWhiteSpace(answer))
                {
                    continue;
                }

                logger.LogInformation(
                    "Chat answered via {Provider} in {ElapsedMs}ms",
                    provisioned.ProviderName,
                    stopwatch.ElapsedMilliseconds);

                return new CopilotChatResponse(answer, DefaultFollowUps(), DateTime.UtcNow);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                HandleProviderFailure(exception, provisioned.ProviderName, "chat");
            }
        }

        if (!anyProviderCalled)
        {
            return ChatUnavailable();
        }

        return new CopilotChatResponse(
            "I could not reach the delivery assistant just now. Please try again shortly.",
            DefaultFollowUps(),
            DateTime.UtcNow);
    }

    private async Task<PersonalDataRedactor> CreateRedactorAsync(CancellationToken cancellationToken) =>
        new(await metricsRetriever.GetMemberNamesAsync(cancellationToken), tenantContext.CurrentUser);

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

        var cached = await responseCache.GetResponseAsync<AiSuggestionResponse>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            logger.LogDebug("Serving cached {Level} insight for {CacheKey}", level, cacheKey);
            return cached;
        }

        var context = await buildContext(cancellationToken);

        AiSuggestionResponse? generated = null;
        if (buildPrompt is not null && agentProvider.IsLiveInferenceAvailable)
        {
            // Sprint names are free text and can contain names.
            var redactor = await CreateRedactorAsync(cancellationToken);
            generated = await TryGenerateWithAgentAsync(level, analysisScope, redactor.Redact(buildPrompt(context)), cancellationToken);
        }

        var response = generated ?? GenerateDeterministicInsight(level, context);

        await responseCache.SaveResponseAsync(cacheKey, response, _configuration.CacheTtl, cancellationToken);
        return response;
    }

    /// <summary>Attempts live generation across the provider chain.</summary>
    /// <returns>A generated insight, or null when generation was skipped, failed, or scored too low.</returns>
    private async Task<AiSuggestionResponse?> TryGenerateWithAgentAsync(
        string level,
        string analysisScope,
        string prompt,
        CancellationToken cancellationToken)
    {
        logger.LogDebug(
            "{Level} prompt built: ~{PromptTokens} tokens against a {Budget} budget ({Headroom} reserved)",
            level,
            TokenBudget.Estimate(prompt),
            _configuration.EffectiveContextTokens,
            _configuration.HeadroomTokens);

        var instructions = _promptBuilder.BuildSystemInstructions(analysisScope);
        var agentChain = agentProvider.BuildAgentChain(instructions, $"ScrumPulse {level} coach");

        foreach (var provisioned in agentChain)
        {
            if (!requestBudgets.TryReserve(provisioned.ProviderName))
            {
                logger.LogInformation(
                    "Skipping {Provider} for {Level} insight: its request budget is spent or paused.",
                    provisioned.ProviderName,
                    level);

                continue;
            }

            try
            {
                var stopwatch = Stopwatch.StartNew();

                var agentResponse = await provisioned.Agent.RunAsync(
                    prompt,
                    options: new ChatClientAgentRunOptions(new ChatOptions
                    {
                        // Both providers support JSON mode, but not the same way of passing a schema.
                        ResponseFormat = ChatResponseFormat.Json
                    }),
                    cancellationToken: cancellationToken);

                stopwatch.Stop();

                var generated = ParseGeneratedInsight(agentResponse.Text);
                if (generated is null || !generated.IsUsable())
                {
                    logger.LogWarning(
                        "{Provider} returned an unusable {Level} insight. Trying the next provider.",
                        provisioned.ProviderName,
                        level);

                    continue;
                }

                var response = ToSuggestionResponse(level, generated);

                if (_configuration.EnableEvaluation)
                {
                    var evaluation = evaluator.Evaluate(response, prompt);

                    logger.LogInformation(
                        "{Level} insight from {Provider} in {ElapsedMs}ms scored {Score}/100 ({Dimensions})",
                        level,
                        provisioned.ProviderName,
                        stopwatch.ElapsedMilliseconds,
                        evaluation.CompositeScore,
                        string.Join(", ", evaluation.DimensionScores.Select(dimension => $"{dimension.Key}={dimension.Value}")));

                    if (evaluation.UngroundedFigures.Count > 0)
                    {
                        logger.LogWarning(
                            "Discarding {Level} insight from {Provider}: figures not found in the metrics: {Figures}.",
                            level,
                            provisioned.ProviderName,
                            string.Join(", ", evaluation.UngroundedFigures));

                        continue;
                    }

                    if (evaluation.CompositeScore < _configuration.MinQualityScore)
                    {
                        // The rule-based analysis is better than a vague answer.
                        logger.LogWarning(
                            "Discarding {Level} insight from {Provider}: scored {Score}, below the {Minimum} bar.",
                            level,
                            provisioned.ProviderName,
                            evaluation.CompositeScore,
                            _configuration.MinQualityScore);

                        continue;
                    }
                }

                return response;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                HandleProviderFailure(exception, provisioned.ProviderName, $"{level} insight");
            }
        }

        logger.LogWarning(
            "No provider produced an acceptable {Level} insight. Serving deterministic analysis.",
            level);

        return null;
    }

    private AiSuggestionResponse GenerateDeterministicInsight(string level, InsightContext context)
    {
        if (!_fallbackGenerators.TryGetValue(level, out var generator))
        {
            // Only when a level is added without a generator.
            logger.LogError("No deterministic generator is registered for level {Level}.", level);

            return new AiSuggestionResponse(
                level,
                "Analysis unavailable",
                "No analysis could be produced for this view.",
                [],
                [],
                "Unknown",
                DateTime.UtcNow);
        }

        return generator.Generate(context);
    }

    /// <summary>
    /// Models sometimes put the JSON in a code fence or a sentence in front of it, so only the outer object is
    /// parsed.
    /// </summary>
    private GeneratedInsight? ParseGeneratedInsight(string? rawResponse)
    {
        if (string.IsNullOrWhiteSpace(rawResponse))
        {
            return null;
        }

        var start = rawResponse.IndexOf('{');
        var end = rawResponse.LastIndexOf('}');

        if (start < 0 || end <= start)
        {
            logger.LogWarning("Model response contained no JSON object.");
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<GeneratedInsight>(
                rawResponse[start..(end + 1)],
                InsightSerializerOptions);
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Model response was not valid JSON.");
            return null;
        }
    }

    private static AiSuggestionResponse ToSuggestionResponse(string level, GeneratedInsight generated) =>
        new(
            level,
            string.IsNullOrWhiteSpace(generated.Title) ? $"{level} delivery analysis" : generated.Title.Trim(),
            generated.Summary!.Trim(),
            [.. generated.KeyFindings!.Where(finding => !string.IsNullOrWhiteSpace(finding)).Select(finding => finding.Trim())],
            [.. generated.Recommendations!.Where(action => !string.IsNullOrWhiteSpace(action)).Select(action => action.Trim())],
            NormaliseRiskLevel(generated.RiskLevel),
            DateTime.UtcNow,
            WasModelGenerated: true);

    private static string NormaliseRiskLevel(string? riskLevel)
    {
        if (string.IsNullOrWhiteSpace(riskLevel))
        {
            return "Unknown";
        }

        var trimmed = riskLevel.Trim();

        return trimmed switch
        {
            _ when trimmed.Contains("critical", StringComparison.OrdinalIgnoreCase) => "Critical",
            _ when trimmed.Contains("high", StringComparison.OrdinalIgnoreCase) => "High",
            _ when trimmed.Contains("medium", StringComparison.OrdinalIgnoreCase) => "Medium",
            _ when trimmed.Contains("low", StringComparison.OrdinalIgnoreCase) => "Low",
            _ => "Unknown"
        };
    }

    private void HandleProviderFailure(Exception exception, string providerName, string operation)
    {
        if (IsQuotaFailure(exception))
        {
            requestBudgets.RecordQuotaExhausted(providerName);

            logger.LogWarning(
                "{Provider} rejected the {Operation} call for quota reasons. Failing over.",
                providerName,
                operation);

            return;
        }

        logger.LogError(
            exception,
            "{Provider} failed during {Operation}. Failing over to the next provider.",
            providerName,
            operation);
    }

    /// <summary>The clients only mention 429 in the message, and each provider words it differently.</summary>
    private static bool IsQuotaFailure(Exception exception)
    {
        var message = exception.Message;

        return message.Contains("429", StringComparison.Ordinal)
            || message.Contains("rate limit", StringComparison.OrdinalIgnoreCase)
            || message.Contains("quota", StringComparison.OrdinalIgnoreCase)
            || message.Contains("resource_exhausted", StringComparison.OrdinalIgnoreCase);
    }

    private static CopilotChatResponse ChatUnavailable() =>
        new(
            "The delivery assistant is unavailable right now, so I cannot answer that. " +
            "The sprint, blocker and capacity dashboards are still live and hold the same data.",
            DefaultFollowUps(),
            DateTime.UtcNow);

    private static List<string> DefaultFollowUps() =>
    [
        "What is putting this sprint at risk?",
        "Which blockers have been open longest?",
        "How is our say-do ratio trending?"
    ];
}

public static class InsightLevels
{
    public const string Individual = "Individual";
    public const string Project = "Project";
    public const string Company = "Company";
}
