namespace ScrumPulse.Tests.Reports;

using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Reports;
using Xunit;

public class SquadGradeTests
{
    private static SprintGrowthSnapshotDto Sprint(
        int delivered = 20, int committed = 20, int finished = 10, int escaped = 0, double reviewHours = 0, int inTime = 0, int late = 0, double mood = 0) =>
        new(Guid.NewGuid(), "Sprint", default, default, delivered, committed, committed == 0 ? 0 : 100.0 * delivered / committed, escaped,
            reviewHours, inTime + late, inTime, mood, committed > 0, finished, inTime, late, IsRunning: false);

    [Theory]
    [InlineData(20, "A+")]
    [InlineData(17, "A+")]
    [InlineData(14, "A")]
    [InlineData(12, "B")]
    [InlineData(9, "C")]
    [InlineData(4, "D")]
    public void Grade_FollowsWhatWasDelivered(int deliveredOfTwenty, string expected) =>
        Assert.Equal(expected, SquadGrade.Calculate([Sprint(deliveredOfTwenty)]).Grade);

    [Fact]
    public void PerfectReviewsAndMood_DoNotHideThatLittleWasDelivered()
    {
        var grade = SquadGrade.Calculate([Sprint(delivered: 1, committed: 40, reviewHours: 1, inTime: 5, mood: 5)]);

        Assert.Equal(("D", 39), (grade.Grade, grade.Score));
        Assert.Contains("Less than a quarter", grade.Limit);
        Assert.Contains("2.5%", grade.Parts.Single(part => part.Name == "Delivery").Explanation);
    }

    [Fact]
    public void LimitIsOnlyMentioned_WhenItLoweredTheGrade()
    {
        Assert.Contains("70%", SquadGrade.Calculate([Sprint(delivered: 13, reviewHours: 1, inTime: 1, mood: 5)]).Limit);
        Assert.Null(SquadGrade.Calculate([Sprint(delivered: 13, escaped: 5)]).Limit);
        Assert.Null(SquadGrade.Calculate([Sprint()]).Limit);
    }

    [Fact]
    public void ALateSprint_IsNotHiddenByAnotherThatDeliveredMoreThanPlanned()
    {
        var delivery = SquadGrade.Calculate([Sprint(delivered: 40), Sprint(delivered: 10)]).Parts[0];

        Assert.Equal(75, delivery.Score);
    }

    [Fact]
    public void EachPart_HasItsOwnScale()
    {
        var grade = SquadGrade.Calculate([Sprint(delivered: 20, finished: 20, escaped: 1, reviewHours: 16, inTime: 3, late: 1, mood: 4)]);

        Assert.Equal([100, 50, 50, 75, 75], grade.Parts.Select(part => part.Score!.Value));
        Assert.Equal((75, "B+"), (grade.Score, grade.Grade));
        Assert.Equal(100, grade.Parts.Sum(part => part.Weight));
    }

    [Fact]
    public void BadFigures_GiveNoPointsButNeverLessThanZero()
    {
        var grade = SquadGrade.Calculate([Sprint(delivered: 0, finished: 2, escaped: 2, reviewHours: 60, late: 3, mood: 1)]);

        Assert.All(grade.Parts, part => Assert.Equal(0, part.Score));
        Assert.Equal(("D", 0), (grade.Grade, grade.Score));
    }

    [Fact]
    public void PartsWithoutData_AreLeftOutInsteadOfGivingPoints()
    {
        var grade = SquadGrade.Calculate([Sprint(delivered: 15, finished: 0)]);

        Assert.Equal(["Quality", "Reviews", "Blockers", "Mood"], grade.Parts.Where(part => part.Score is null).Select(part => part.Name));
        Assert.Equal(75, grade.Score);
    }

    [Fact]
    public void WithoutACommitment_ThereIsNoGrade() =>
        Assert.Equal((SquadGrade.NotEnoughData, 0), (SquadGrade.Calculate([Sprint(committed: 0, mood: 5)]).Grade, SquadGrade.Calculate([]).Score));
}
