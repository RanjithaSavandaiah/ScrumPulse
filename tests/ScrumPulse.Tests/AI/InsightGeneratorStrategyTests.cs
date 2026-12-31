namespace ScrumPulse.Tests.AI;

using ScrumPulse.AI.Strategies;
using Xunit;

public class InsightGeneratorStrategyTests
{
    [Fact]
    public async Task IndividualInsightGenerator_WhenEmptyContext_ReturnsNoData()
    {
        var generator = new IndividualInsightGenerator();
        Assert.Equal("Individual", generator.Level);

        var context = new InsightContext { MemberName = "Test Developer" };
        var result = generator.Generate(context);

        Assert.Equal("Individual", result.Level);
        Assert.Equal(IInsightGenerator.NoData, result.RiskLevel);
        Assert.Equal(["Nothing has been recorded for Test Developer yet."], result.KeyFindings);
    }

    [Fact]
    public async Task IndividualInsightGenerator_WithSlowReviews_SuggestsAFixedTimeForThem()
    {
        var generator = new IndividualInsightGenerator();
        var context = new InsightContext
        {
            MemberName = "John Doe",
            TotalAssigned = 5,
            CompletedItems = 4,
            TotalStoryPoints = 13,
            AvgDevCycleHours = 12.5,
            AvgReviewLatencyHours = 8.2, // more than 6
            HappinessIndex = 8,
            SmRating = 9,
            StandupCount = 10
        };

        var result = generator.Generate(context);

        Assert.Contains(result.KeyFindings, finding => finding.Contains("waited 8.2h for a review"));
        Assert.Contains(result.ActionableRecommendations, recommendation => recommendation.Contains("fixed time for reviews"));
        Assert.Contains("Low", result.RiskLevel);
    }

    [Fact]
    public async Task IndividualInsightGenerator_WithLowHappiness_AsksAboutTheWorkload()
    {
        var generator = new IndividualInsightGenerator();
        var context = new InsightContext
        {
            MemberName = "Jane Smith",
            TotalAssigned = 3,
            CompletedItems = 3,
            TotalStoryPoints = 8,
            AvgReviewLatencyHours = 3.0,
            HappinessIndex = 2,
            SmRating = 7,
            StandupCount = 5
        };

        var result = generator.Generate(context);

        Assert.Contains(result.ActionableRecommendations, recommendation => recommendation.Contains("too much work"));
        Assert.Equal("Medium", result.RiskLevel);
    }

    [Fact]
    public void IndividualInsightGenerator_WithoutAReview_DoesNotReportLowHappiness()
    {
        var result = new IndividualInsightGenerator().Generate(new InsightContext { MemberName = "Jane Smith", TotalAssigned = 3, StandupCount = 5 });

        Assert.Equal("Low", result.RiskLevel);
        Assert.Contains("There is no 1:1 review yet.", result.KeyFindings);
    }

    [Fact]
    public async Task SprintInsightGenerator_WhenEmptyContext_ReturnsNoData()
    {
        var generator = new SprintInsightGenerator();
        Assert.Equal("Project", generator.Level);

        var context = new InsightContext { SprintName = "Sprint 99" };
        var result = generator.Generate(context);

        Assert.Equal("Project", result.Level);
        Assert.Equal(IInsightGenerator.NoData, result.RiskLevel);
    }

    [Fact]
    public async Task SprintInsightGenerator_WithBlockers_FlagsHighRisk()
    {
        var generator = new SprintInsightGenerator();
        var context = new InsightContext
        {
            SprintName = "Sprint 12",
            CommittedPoints = 40,
            DeliveredPoints = 25,
            ActiveBlockers = 3, // > 2 -> High risk
            ConfidenceScore = 6,
            TotalTechTalks = 2
        };

        var result = generator.Generate(context);

        Assert.Contains("High", result.RiskLevel);
        Assert.Contains(result.KeyFindings, finding => finding.Contains("3 blockers are open"));
        Assert.Contains(result.ActionableRecommendations, recommendation => recommendation.Contains("who can solve the open blockers"));
    }

    [Fact]
    public async Task CompanyInsightGenerator_WhenEmptyContext_ReturnsNoData()
    {
        var generator = new CompanyInsightGenerator();
        Assert.Equal("Company", generator.Level);

        var context = new InsightContext();
        var result = generator.Generate(context);

        Assert.Equal("Company", result.Level);
        Assert.Equal(IInsightGenerator.NoData, result.RiskLevel);
    }

    [Fact]
    public async Task CompanyInsightGenerator_WithEscapedDefectsAndBlockers_ComputesRates()
    {
        var generator = new CompanyInsightGenerator();
        var context = new InsightContext
        {
            SprintsCount = 5,
            TotalWorkItems = 50,
            CompletedItems = 45,
            TotalStoryPoints = 120,
            EscapedDefects = 4, // 4/50 = 8% > 5% -> High
            TotalBlockers = 10,
            ActiveBlockers = 4, // >= 3 -> High
            ResolvedBlockers = 6,
            TotalKudos = 15,
            TotalTechTalks = 6
        };

        var result = generator.Generate(context);

        Assert.Contains("High", result.RiskLevel);
        Assert.Contains(result.KeyFindings, finding => finding.Contains("120 story points"));
        Assert.Contains(result.KeyFindings, finding => finding.Contains("8%"));
        Assert.Contains(result.KeyFindings, finding => finding.Contains("60%")); // 6/10 resolved = 60%
        Assert.Contains(result.KeyFindings, finding => finding.Contains("15 kudos"));
    }
}
