namespace ScrumPulse.Tests.AI;

using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.AI.Configuration;
using ScrumPulse.AI.Evaluation;
using ScrumPulse.AI.Orchestration;
using ScrumPulse.AI.Strategies;
using Xunit;

public sealed class InsightWorkflowDiagramTests
{
    [Fact]
    public void TheDiagramInTheDocumentation_IsTheRealWorkflow()
    {
        var configuration = new AgentConfiguration();
        var workflow = new InsightWorkflow(
            new ScriptedAgentProvider(() => "", () => ""),
            new AiResponseEvaluator(),
            new RuleBasedAnalysis([], NullLogger<RuleBasedAnalysis>.Instance),
            configuration,
            NullLogger<InsightWorkflow>.Instance);

        var drawn = workflow.Draw().ReplaceLineEndings("\n").Trim();

        Assert.True(Documentation().Contains(drawn, StringComparison.Ordinal), $"Copy this to ARCHITECTURE.md:\n{drawn}");
    }

    private static string Documentation([CallerFilePath] string thisFile = "") =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "..", "ARCHITECTURE.md")).ReplaceLineEndings("\n");
}
