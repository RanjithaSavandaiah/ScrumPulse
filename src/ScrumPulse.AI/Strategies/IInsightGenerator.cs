namespace ScrumPulse.AI.Strategies;

using ScrumPulse.Application.DTOs;

/// <summary>Rule-based analysis for when no model is available.</summary>
public interface IInsightGenerator
{
    const string NoData = "No data";

    // Individual, Project, or Company.
    string Level { get; }

    AiSuggestionResponse Generate(InsightContext context);
}

/// <summary>Metrics for one analysis. Fields that do not apply stay zero and are shown as "not yet measurable".</summary>
public class InsightContext
{
    public Guid? MemberId { get; set; }
    public Guid? SprintId { get; set; }
    public string? MemberName { get; set; }
    public string? SprintName { get; set; }

    public int TotalAssigned { get; set; }
    public int CompletedItems { get; set; }
    public int TotalStoryPoints { get; set; }
    public double TotalLeaveDays { get; set; }
    public double NetCapacityHours { get; set; }
    public int StandupCount { get; set; }
    public int TechTalksGiven { get; set; }
    public int KudosReceived { get; set; }
    public double AvgDevCycleHours { get; set; }
    public double AvgReviewLatencyHours { get; set; }
    public int HappinessIndex { get; set; }
    public int SmRating { get; set; }
    public int ActiveBlockers { get; set; }
    public int CommittedPoints { get; set; }
    public int DeliveredPoints { get; set; }
    public int ConfidenceScore { get; set; }
    public string? LastActionItems { get; set; }
    public int TotalTechTalks { get; set; }
    public int TotalWorkItems { get; set; }
    public int EscapedDefects { get; set; }
    public int TotalBlockers { get; set; }
    public int ResolvedBlockers { get; set; }
    public int TotalKudos { get; set; }
    public int SprintsCount { get; set; }
}
