namespace ScrumPulse.Application.Integration;

public enum ReviewCommentTheme
{
    Unclassified = 0,

    NamingAndReadability = 1,

    TestCoverage = 2,

    ErrorHandling = 3,

    Performance = 4,

    Security = 5,

    DesignAndDuplication = 6,

    Documentation = 7,

    Clarification = 8,

    Approval = 9
}

/// <param name="DistinctPullRequestCount">
/// Ten hits on one review is a thorough reviewer; eight reviews is a squad-wide gap.
/// </param>
public readonly record struct ReviewThemeSummary(
    ReviewCommentTheme Theme,
    int OccurrenceCount,
    int DistinctPullRequestCount,
    int RecurringPhraseCount);

public sealed record ReviewInsightReport(
    int TotalComments,
    int ActionableComments,
    IReadOnlyList<ReviewThemeSummary> Themes,
    IReadOnlyList<string> CoachingSignals)
{
    public static ReviewInsightReport Empty { get; } = new(0, 0, [], []);

    // Low when reviews only say "LGTM".
    public double ActionableRatio => TotalComments == 0 ? 0 : (double)ActionableComments / TotalComments;
}
