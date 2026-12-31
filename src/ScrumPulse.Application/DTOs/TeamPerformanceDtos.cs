namespace ScrumPulse.Application.DTOs;

public record TeamPerformanceSummaryDto(
    string TeamName,
    string PerformanceGrade,
    int OverallScore,
    string Headline,
    int SprintsAnalyzed,
    DateTime EvaluatedAtUtc,
    IReadOnlyList<GrowthMetricDto> Metrics,
    IReadOnlyList<SprintGrowthSnapshotDto> SprintSnapshots,
    IReadOnlyList<TeamHighlightDto> Highlights,
    TeamEngagementDto Engagement,
    IReadOnlyList<GradePartDto> GradeParts,
    string? GradeLimit
);

/// <param name="Limit">Why the grade is lower than its parts would give, or null.</param>
public record SquadGradeDto(string Grade, int Score, IReadOnlyList<GradePartDto> Parts, string? Limit);

/// <param name="Score">0 to 100, or null when there is no data. Such a part does not count.</param>
public record GradePartDto(string Name, int Weight, int? Score, string Explanation);

public record GrowthMetricDto(
    string MetricName,
    string Category,
    double CurrentValue,
    double PreviousValue,
    double DeltaPercent,
    string TrendDirection,
    string Unit,
    string ClientLabel,
    string Icon
);

/// <param name="AvgPrReviewHours">0 when nothing was reviewed.</param>
/// <param name="TeamMoodAvg">0 when nobody recorded a mood.</param>
public record SprintGrowthSnapshotDto(
    Guid SprintId,
    string SprintName,
    DateTime StartDate,
    DateTime EndDate,
    int DeliveredPoints,
    int CommittedPoints,
    double SayDoPercent,
    int EscapedDefects,
    double AvgPrReviewHours,
    int BlockersRaised,
    int BlockersResolved,
    double TeamMoodAvg,
    bool HasCommitment,
    int FinishedItems,
    int BlockersInTime,
    int BlockersLate,
    bool IsRunning
);

public record TeamHighlightDto(
    string Icon,
    string Category,
    string Statement,
    string Sentiment
);

public record TeamEngagementDto(
    double AvgMoodScore,
    int TotalKudosGiven,
    int TechTalksDelivered,
    int TechDebtItemsResolved,
    double KudosPerSprint,
    double TechTalksPerSprint,
    string EngagementGrade
);
