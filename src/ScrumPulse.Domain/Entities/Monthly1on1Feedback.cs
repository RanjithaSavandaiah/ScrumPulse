namespace ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Common;

public class Monthly1on1Feedback : BaseEntity
{
    public Guid TeamMemberId { get; set; }
    public TeamMember? TeamMember { get; set; }

    public string MonthYear { get; set; } = string.Empty;
    public string ScrumMasterFeedback { get; set; } = string.Empty;
    public string CdlFeedback { get; set; } = string.Empty;
    public string ClientFeedback { get; set; } = string.Empty;
    public string SelfReflection { get; set; } = string.Empty;

    /// <summary>1 to 5, as rated in the review form.</summary>
    public int SmRating { get; set; } = 5;

    /// <summary>1 (at risk) to 5 (exceptional), as rated in the review form.</summary>
    public int HappinessIndex { get; set; } = 5;

    /// <summary>Ratings below this suggest somebody may need support.</summary>
    public const int LowHappinessThreshold = 3;

    public string ActionItems { get; set; } = string.Empty;
    public string NextMonthGoals { get; set; } = string.Empty;

    public string? AiSynthesizedStrengths { get; set; }
    public string? AiGrowthRecommendations { get; set; }
    public string? AiBurnoutRiskAssessment { get; set; }
}
