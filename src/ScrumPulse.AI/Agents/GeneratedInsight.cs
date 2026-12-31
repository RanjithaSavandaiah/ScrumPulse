namespace ScrumPulse.AI.Agents;

using ScrumPulse.Application.DTOs;

/// <summary>What an insight agent should return. All nullable, because models do not always follow the schema.</summary>
public sealed record GeneratedInsight(
    string? Title,
    string? Summary,
    List<string>? KeyFindings,
    List<string>? Recommendations,
    string? RiskLevel)
{
    private static readonly string[] RiskLevels = ["Critical", "High", "Medium", "Low"];

    /// <summary>Null when there is no JSON, or no summary, finding or recommendation in it.</summary>
    public static GeneratedInsight? Parse(string? answer) =>
        ModelJson.Read<GeneratedInsight>(answer) is { Summary: { } summary, KeyFindings.Count: > 0, Recommendations.Count: > 0 } insight
        && !string.IsNullOrWhiteSpace(summary)
            ? insight
            : null;

    public AiSuggestionResponse ToResponse(string level) => new(
        level,
        string.IsNullOrWhiteSpace(Title) ? $"{level} delivery analysis" : Title.Trim(),
        Summary!.Trim(),
        WithoutEmpty(KeyFindings!),
        WithoutEmpty(Recommendations!),
        RiskLevels.FirstOrDefault(risk => RiskLevel?.Contains(risk, StringComparison.OrdinalIgnoreCase) == true) ?? "Unknown",
        DateTime.UtcNow,
        WasModelGenerated: true);

    private static List<string> WithoutEmpty(List<string> texts) =>
        [.. texts.Where(text => !string.IsNullOrWhiteSpace(text)).Select(text => text.Trim())];
}
