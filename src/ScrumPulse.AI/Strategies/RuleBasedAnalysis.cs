namespace ScrumPulse.AI.Strategies;

using Microsoft.Extensions.Logging;
using ScrumPulse.Application.DTOs;

/// <summary>The analysis without a model. Always available, so a view never stays empty.</summary>
public sealed class RuleBasedAnalysis(IEnumerable<IInsightGenerator> generators, ILogger<RuleBasedAnalysis> logger)
{
    private readonly Dictionary<string, IInsightGenerator> _generators = generators.ToDictionary(
        generator => generator.Level,
        StringComparer.OrdinalIgnoreCase);

    public AiSuggestionResponse Generate(string level, InsightContext context)
    {
        if (_generators.TryGetValue(level, out var generator)) return generator.Generate(context);

        // Only when a level is added without a generator.
        logger.LogError("No rule-based analysis is registered for level {Level}.", level);

        return new AiSuggestionResponse(
            level,
            "Analysis unavailable",
            "No analysis could be produced for this view.",
            [],
            [],
            "Unknown",
            DateTime.UtcNow);
    }
}
