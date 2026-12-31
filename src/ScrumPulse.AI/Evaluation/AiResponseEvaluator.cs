namespace ScrumPulse.AI.Evaluation;

using ScrumPulse.Application.DTOs;

/// <summary>Scores a generated answer from 0 to 100.</summary>
public class AiResponseEvaluator
{
    /// <summary>
    /// An invented figure always fails, whatever the score. Recommendations are not checked because they set new
    /// targets.
    /// </summary>
    public EvaluationResult Evaluate(AiSuggestionResponse response, string sourceMetrics)
    {
        var scores = new Dictionary<string, int>();

        int coverageScore = EvaluateDataCoverage(response.KeyFindings);
        scores["DataCoverage"] = coverageScore;

        int actionabilityScore = EvaluateActionability(response.ActionableRecommendations);
        scores["Actionability"] = actionabilityScore;

        int riskScore = EvaluateRiskCalibration(response.RiskLevel, response.KeyFindings);
        scores["RiskCalibration"] = riskScore;

        int completenessScore = EvaluateCompleteness(response);
        scores["Completeness"] = completenessScore;

        int compositeScore = (int)scores.Values.Average();

        var ungroundedFigures = FigureGrounding.FindUngroundedFigures(
            [response.Title, response.Summary, .. response.KeyFindings],
            sourceMetrics);

        return new EvaluationResult(
            compositeScore,
            scores,
            compositeScore >= 60 && ungroundedFigures.Count == 0,
            ungroundedFigures);
    }

    private static int EvaluateDataCoverage(IReadOnlyList<string> findings)
    {
        if (findings.Count == 0) return 0;

        int dataBackedCount = findings.Count(finding =>
            finding.Contains("hrs", StringComparison.OrdinalIgnoreCase) ||
            finding.Contains("points", StringComparison.OrdinalIgnoreCase) ||
            finding.Contains('%') ||
            finding.Contains("/10", StringComparison.OrdinalIgnoreCase) ||
            finding.Any(char.IsDigit));

        return Math.Min(100, (int)((dataBackedCount / (double)findings.Count) * 100));
    }

    private static int EvaluateActionability(IReadOnlyList<string> recommendations)
    {
        if (recommendations.Count == 0) return 0;

        int actionableCount = recommendations.Count(recommendation =>
            recommendation.Contains("prioritize", StringComparison.OrdinalIgnoreCase) ||
            recommendation.Contains("schedule", StringComparison.OrdinalIgnoreCase) ||
            recommendation.Contains("enforce", StringComparison.OrdinalIgnoreCase) ||
            recommendation.Contains("leverage", StringComparison.OrdinalIgnoreCase) ||
            recommendation.Contains("continue", StringComparison.OrdinalIgnoreCase) ||
            recommendation.Contains("coordinate", StringComparison.OrdinalIgnoreCase) ||
            recommendation.Contains("encourage", StringComparison.OrdinalIgnoreCase) ||
            recommendation.Contains("escalate", StringComparison.OrdinalIgnoreCase) ||
            recommendation.Length > 30); // Short recommendations tend to be vague

        return Math.Min(100, (int)((actionableCount / (double)recommendations.Count) * 100));
    }

    private static int EvaluateRiskCalibration(string riskLevel, IReadOnlyList<string> findings)
    {
        int warningCount = findings.Count(finding => finding.Contains("[WARNING]", StringComparison.OrdinalIgnoreCase) || finding.Contains("WARNING", StringComparison.OrdinalIgnoreCase) || finding.Contains("RISK", StringComparison.OrdinalIgnoreCase));
        bool hasHighRisk = riskLevel.Contains("High", StringComparison.OrdinalIgnoreCase);
        bool hasMediumRisk = riskLevel.Contains("Medium", StringComparison.OrdinalIgnoreCase);

        if (warningCount >= 2 && hasHighRisk) return 100;
        if (warningCount == 1 && hasMediumRisk) return 90;
        if (warningCount == 0 && !hasHighRisk && !hasMediumRisk) return 100;
        return 60; // Misalignment between findings and risk level
    }

    private static int EvaluateCompleteness(AiSuggestionResponse response)
    {
        int score = 0;
        if (!string.IsNullOrWhiteSpace(response.Title)) score += 20;
        if (!string.IsNullOrWhiteSpace(response.Summary)) score += 20;
        if (response.KeyFindings.Count >= 3) score += 20;
        if (response.ActionableRecommendations.Count >= 2) score += 20;
        if (!string.IsNullOrWhiteSpace(response.RiskLevel)) score += 20;
        return score;
    }
}

public record EvaluationResult(
    int CompositeScore,
    Dictionary<string, int> DimensionScores,
    bool PassesQualityGate,
    IReadOnlyList<string> UngroundedFigures);
