namespace ScrumPulse.AI.Agents;

using System.Text.Json.Serialization;

/// <summary>What an insight agent should return. All nullable, because models do not always follow the schema.</summary>
public sealed class GeneratedInsight
{
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("summary")]
    public string? Summary { get; set; }

    [JsonPropertyName("keyFindings")]
    public List<string>? KeyFindings { get; set; }

    [JsonPropertyName("recommendations")]
    public List<string>? Recommendations { get; set; }

    [JsonPropertyName("riskLevel")]
    public string? RiskLevel { get; set; }

    // An answer without findings is useless.
    public bool IsUsable() =>
        !string.IsNullOrWhiteSpace(Summary) &&
        KeyFindings is { Count: > 0 } &&
        Recommendations is { Count: > 0 };
}
