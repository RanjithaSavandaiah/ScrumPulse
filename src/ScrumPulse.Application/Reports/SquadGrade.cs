namespace ScrumPulse.Application.Reports;

using ScrumPulse.Application.DTOs;

/// <summary>
/// The grade of a squad. Only what was measured counts: a part without data is left out and the others weigh more.
/// </summary>
public static class SquadGrade
{
    public const string NotEnoughData = "N/A";

    private const double WorstEscapedShare = 10;
    private const double GoodReviewHours = 8;
    private const double WorstReviewHours = 24;
    private const double BestMood = 5;

    private static readonly (int Score, string Grade)[] Grades = [(90, "A+"), (80, "A"), (70, "B+"), (60, "B"), (40, "C"), (0, "D")];

    /// <param name="sprints">Only sprints that have ended. A running one has not delivered yet.</param>
    public static SquadGradeDto Calculate(IReadOnlyList<SprintGrowthSnapshotDto> sprints)
    {
        var delivery = Average(sprints.Where(sprint => sprint.HasCommitment).Select(sprint => Math.Min(100, sprint.SayDoPercent)));
        var reviewHours = Average(sprints.Where(sprint => sprint.AvgPrReviewHours > 0).Select(sprint => sprint.AvgPrReviewHours));
        var mood = Average(sprints.Where(sprint => sprint.TeamMoodAvg > 0).Select(sprint => sprint.TeamMoodAvg));

        var finished = sprints.Sum(sprint => sprint.FinishedItems);
        double? escapedShare = finished == 0 ? null : 100.0 * sprints.Sum(sprint => sprint.EscapedDefects) / finished;

        var inTime = sprints.Sum(sprint => sprint.BlockersInTime);
        var judged = inTime + sprints.Sum(sprint => sprint.BlockersLate);
        double? blockers = judged == 0 ? null : 100.0 * inTime / judged;

        GradePartDto[] parts =
        [
            Part("Delivery", 40, delivery, delivery is null
                ? "No sprint has committed story points"
                : $"{delivery:0.#}% of the committed points were delivered. More than 100% counts as 100%"),
            Part("Quality", 25, 100 - 100 * escapedShare / WorstEscapedShare, escapedShare is null
                ? "Nothing was finished"
                : $"{escapedShare:0.#}% of the finished items are bugs from production. 10% or more gives no points"),
            Part("Reviews", 15, 100 * (WorstReviewHours - reviewHours) / (WorstReviewHours - GoodReviewHours), reviewHours is null
                ? "No reviews were recorded"
                : $"A review takes {reviewHours:0.#} working hours. Up to 8 gives all points, 24 or more none"),
            Part("Blockers", 10, blockers, blockers is null
                ? "No blockers were recorded"
                : $"{inTime} of {judged} blockers were solved in time"),
            Part("Mood", 10, 100 * (mood - 1) / (BestMood - 1), mood is null
                ? "Nobody recorded a mood in the standups"
                : $"The mood in the standups is {mood:0.#} out of 5")
        ];

        if (delivery is null)
        {
            return new SquadGradeDto(NotEnoughData, 0, parts, null);
        }

        GradePartDto[] measured = [.. parts.Where(part => part.Score is not null)];
        var score = (int)Math.Round((double)measured.Sum(part => part.Score!.Value * part.Weight) / measured.Sum(part => part.Weight));

        // Fast reviews do not make up for a sprint in which little was delivered.
        (int Highest, string? Reason) = delivery switch
        {
            < 25 => (39, "Less than a quarter of the commitment was delivered, so the grade is D."),
            < 50 => (59, "Less than half of the commitment was delivered, so the grade cannot be better than C."),
            < 70 => (69, "Less than 70% of the commitment was delivered, so the grade cannot be better than B."),
            _ => (100, null)
        };

        var result = Math.Min(score, Highest);

        return new SquadGradeDto(
            Grades.First(grade => result >= grade.Score).Grade,
            result,
            parts,
            score > Highest ? Reason : null);
    }

    private static GradePartDto Part(string name, int weight, double? score, string explanation) =>
        new(name, weight, score is null ? null : (int)Math.Round(Math.Clamp(score.Value, 0, 100)), explanation);

    private static double? Average(IEnumerable<double> values) => values.Select(value => (double?)value).Average();
}
