namespace ScrumPulse.Domain.Enums;

/// <summary>How much text of a board is imported.</summary>
public enum ContentSensitivityPolicy
{
    // Only what the metrics need.
    MetricsOnly = 0,

    RedactedTitles = 1,

    RedactedTitlesAndDescriptions = 2
}
