namespace ScrumPulse.AI.Telemetry;

using System.Diagnostics;
using System.Diagnostics.Metrics;

/// <summary>
/// The agents and workflows report their calls, duration and tokens under this name. Prompts and answers are never
/// part of it. The counter shows whether answers of a provider are used, so a model that was switched off is noticed.
/// </summary>
public static class AiTelemetry
{
    public const string SourceName = "ScrumPulse.AI";

    public const string Rules = "rules";

    internal static readonly ActivitySource Source = new(SourceName);

    private static readonly Meter Meter = new(SourceName);

    private static readonly Counter<int> Answers = Meter.CreateCounter<int>(
        "scrumpulse.ai.answers",
        description: "Answers per feature and provider, and what became of them.");

    public static void RecordAnswer(string feature, string provider, string outcome) =>
        Answers.Add(1, new("feature", feature), new("provider", provider), new("outcome", outcome));
}

public static class AnswerOutcome
{
    public const string Accepted = "accepted";
    public const string Unusable = "unusable";
    public const string InventedFigure = "invented_figure";
    public const string LowScore = "low_score";
    public const string Failed = "failed";
    public const string OverLimit = "over_limit";
}
