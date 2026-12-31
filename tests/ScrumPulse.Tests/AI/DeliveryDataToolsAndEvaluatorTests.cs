namespace ScrumPulse.Tests.AI;

using Microsoft.Extensions.AI;
using ScrumPulse.AI.Agents;
using ScrumPulse.AI.Evaluation;
using ScrumPulse.AI.Prompt;
using ScrumPulse.AI.Retrieval;
using ScrumPulse.AI.Strategies;
using ScrumPulse.Application.DTOs;
using Xunit;

public class DeliveryDataToolsTests
{
    private static readonly PersonalDataRedactor Redactor = new(["Anna"]);

    private static async Task<string> Invoke(IDeliveryMetricsRetriever retriever, string name, AIFunctionArguments? args = null)
    {
        var tool = DeliveryDataTools.CreateFor(retriever, Redactor).OfType<AIFunction>().Single(candidate => candidate.Name == name);
        var result = await tool.InvokeAsync(args ?? []);
        return result?.ToString() ?? string.Empty;
    }

    [Fact]
    public void CreateFor_ExposesOnlySquadLevelReadOnlyTools()
    {
        var names = DeliveryDataTools.CreateFor(new StubRetriever(), Redactor).Select(tool => tool.Name).ToList();

        Assert.Equal(
            ["get_active_sprint_status", "get_open_blockers", "get_delivery_trends"],
            names);
    }

    [Fact]
    public async Task ActiveSprint_NoneActive()
    {
        Assert.Contains("No sprint is currently active", await Invoke(new StubRetriever(), "get_active_sprint_status"));
    }

    [Fact]
    public async Task ActiveSprint_ReportsSayDoRatio()
    {
        var retriever = new StubRetriever
        {
            ActiveSprint = new InsightContext { SprintName = "S1", CommittedPoints = 20, DeliveredPoints = 15, ActiveBlockers = 2, ConfidenceScore = 7 }
        };

        var text = await Invoke(retriever, "get_active_sprint_status");

        Assert.Contains("75%", text);
        Assert.Contains("Unresolved blockers: 2", text);
    }

    [Fact]
    public async Task ActiveSprint_NothingCommitted_IsNotMeasurable()
    {
        var retriever = new StubRetriever { ActiveSprint = new InsightContext { SprintName = "S1" } };

        Assert.Contains("not measurable", await Invoke(retriever, "get_active_sprint_status"));
    }

    [Fact]
    public async Task OpenBlockers_EmptyAndPopulated()
    {
        Assert.Contains("No blockers", await Invoke(new StubRetriever(), "get_open_blockers"));

        var retriever = new StubRetriever
        {
            Blockers = [new BlockerSummary("Environment", 12.5, true), new BlockerSummary("Dependency", 2, false)]
        };
        var text = await Invoke(retriever, "get_open_blockers");

        Assert.Contains("- cause: Environment | waiting 12.5h | SLA BREACHED", text);
        Assert.Contains("- cause: Dependency | waiting 2.0h", text);
        Assert.Equal(10, retriever.LastMaximum);
    }

    [Fact]
    public async Task DeliveryTrends_WithAndWithoutWork()
    {
        Assert.Contains("not measurable", await Invoke(new StubRetriever(), "get_delivery_trends"));

        var retriever = new StubRetriever { Portfolio = new InsightContext { TotalWorkItems = 4, CompletedItems = 3, SprintsCount = 2 } };
        var text = await Invoke(retriever, "get_delivery_trends");

        Assert.Contains("3 of 4 complete (75%)", text);
        Assert.Contains("Sprints recorded: 2", text);
    }

    private sealed class StubRetriever : IDeliveryMetricsRetriever
    {
        public InsightContext? ActiveSprint { get; set; }
        public InsightContext Portfolio { get; set; } = new();
        public IReadOnlyList<BlockerSummary> Blockers { get; set; } = [];
        public int LastMaximum { get; private set; }

        public Task<InsightContext> BuildMemberContextAsync(Guid memberId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new InsightContext());

        public Task<InsightContext> BuildSprintContextAsync(Guid sprintId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new InsightContext());

        public Task<InsightContext> BuildPortfolioContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(Portfolio);

        public Task<InsightContext?> BuildActiveSprintContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(ActiveSprint);

        public Task<IReadOnlyList<BlockerSummary>> GetOpenBlockersAsync(int maximumResults, CancellationToken cancellationToken = default)
        {
            LastMaximum = maximumResults;
            return Task.FromResult(Blockers);
        }

        public Task<IReadOnlyList<string>> GetMemberNamesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>([]);
    }
}

public class AiResponseEvaluatorTests
{
    private const string SourceMetrics = """
        Story points delivered: 30
        Average PR review turnaround: 4.2 hours
        Happiness index: 8.0 out of 10
        Work items completed: 1200 (71%)
        """;

    [Fact]
    public void InventedFigures_FailTheGate_EvenWhenEveryScoreIsPerfect()
    {
        var result = new AiResponseEvaluator().Evaluate(Response(
            findings: ["Velocity 45 points", "Review latency 4 hrs", "Morale 3/10"],
            recommendations: ["Prioritize blocker triage", "Schedule pairing for reviews"]), SourceMetrics);

        Assert.Equal(100, result.CompositeScore);
        Assert.Equal(["45", "3"], result.UngroundedFigures);
        Assert.False(result.PassesQualityGate);
    }

    [Theory]
    [InlineData("Review turnaround is 4.2 hours", true)]
    [InlineData("Review turnaround is 4 hours", true)]
    [InlineData("Review turnaround is 4.3 hours", false)]
    [InlineData("Completed 1,200 items, or 71%", true)]
    [InlineData("Completed 72% of items", false)]
    [InlineData("Raise this in the next 1:1", true)]
    [InlineData("Performance dipped in Q3", true)]
    public void Figures_AreMatchedAgainstTheSource(string finding, bool grounded)
    {
        var result = new AiResponseEvaluator().Evaluate(Response(findings: [finding]), SourceMetrics);

        Assert.Equal(grounded, result.UngroundedFigures.Count == 0);
    }

    [Fact]
    public void Recommendations_MaySetNewTargets()
    {
        var result = new AiResponseEvaluator().Evaluate(
            Response(recommendations: ["Bring review turnaround below 2 hours"]), SourceMetrics);

        Assert.Empty(result.UngroundedFigures);
    }

    private static AiSuggestionResponse Response(
        List<string>? findings = null,
        List<string>? recommendations = null,
        string risk = "Low",
        string title = "T",
        string summary = "S") =>
        new("Company", title, summary, findings ?? [], recommendations ?? [], risk, DateTime.UtcNow);

    [Fact]
    public void EmptyResponse_FailsQualityGate()
    {
        var result = new AiResponseEvaluator().Evaluate(Response(title: "", summary: "", risk: ""), SourceMetrics);

        Assert.Equal(0, result.DimensionScores["DataCoverage"]);
        Assert.Equal(0, result.DimensionScores["Actionability"]);
        Assert.Equal(0, result.DimensionScores["Completeness"]);
        Assert.False(result.PassesQualityGate);
    }

    [Fact]
    public void WellFormedResponse_PassesQualityGate()
    {
        var result = new AiResponseEvaluator().Evaluate(Response(
            findings: ["Velocity 30 points", "Review latency 4 hrs", "Morale 8/10"],
            recommendations: ["Prioritize blocker triage", "Schedule pairing for reviews"]), SourceMetrics);

        Assert.Equal(100, result.DimensionScores["DataCoverage"]);
        Assert.Equal(100, result.DimensionScores["Actionability"]);
        Assert.Equal(100, result.DimensionScores["RiskCalibration"]);
        Assert.Equal(100, result.DimensionScores["Completeness"]);
        Assert.True(result.PassesQualityGate);
    }

    [Fact]
    public void PartialCoverageAndVagueRecommendations_LowerScores()
    {
        var result = new AiResponseEvaluator().Evaluate(Response(
            findings: ["Team is fine", "Velocity 30 points"],
            recommendations: ["Do better", "Escalate the VPN access issue"]), SourceMetrics);

        Assert.Equal(50, result.DimensionScores["DataCoverage"]);
        Assert.Equal(50, result.DimensionScores["Actionability"]);
        Assert.Equal(80, result.DimensionScores["Completeness"]);
    }

    [Theory]
    [InlineData(new[] { "WARNING a", "RISK b" }, "High", 100)]
    [InlineData(new[] { "[WARNING] a" }, "Medium", 90)]
    [InlineData(new string[0], "Low", 100)]
    [InlineData(new string[0], "High", 60)]
    [InlineData(new[] { "WARNING a" }, "Low", 60)]
    public void RiskCalibration_MatchesWarningsToLevel(string[] findings, string risk, int expected)
    {
        var result = new AiResponseEvaluator().Evaluate(Response(findings: [.. findings], risk: risk), SourceMetrics);

        Assert.Equal(expected, result.DimensionScores["RiskCalibration"]);
    }
}
