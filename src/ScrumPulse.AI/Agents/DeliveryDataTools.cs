namespace ScrumPulse.AI.Agents;

using Microsoft.Extensions.AI;
using ScrumPulse.AI.Retrieval;

/// <summary>
/// Functions the assistant can call to look up delivery data. Read-only, limited to the squad of the session, and
/// without titles of blockers. Names somebody has put into the name of a sprint are removed by the agent.
/// </summary>
public static class DeliveryDataTools
{
    private const int MaximumBlockersReturned = 10;

    public static IReadOnlyList<AITool> CreateFor(IDeliveryMetricsRetriever retriever) =>
    [
        AIFunctionFactory.Create(
            async (CancellationToken cancellationToken) =>
            {
                var sprint = await retriever.BuildActiveSprintContextAsync(cancellationToken);

                if (sprint is null)
                {
                    return "No sprint is currently active for this squad.";
                }

                var sayDoRatio = sprint.CommittedPoints > 0
                    ? $"{sprint.DeliveredPoints / (double)sprint.CommittedPoints * 100:F0}%"
                    : "not measurable, nothing committed";

                return $"""
                    Sprint: {sprint.SprintName}
                    Committed story points: {sprint.CommittedPoints}
                    Delivered story points: {sprint.DeliveredPoints}
                    Say-do ratio: {sayDoRatio}
                    Unresolved blockers: {sprint.ActiveBlockers}
                    Squad confidence: {sprint.ConfidenceScore} out of 10
                    Leave days booked across the squad: {sprint.TotalLeaveDays:F1}
                    """;
            },
            name: "get_active_sprint_status",
            description: "Returns commitment, delivery, blocker count and confidence for the sprint currently in flight."),

        AIFunctionFactory.Create(
            async (CancellationToken cancellationToken) =>
            {
                var blockers = await retriever.GetOpenBlockersAsync(MaximumBlockersReturned, cancellationToken);

                if (blockers.Count == 0)
                {
                    return "Open blockers: 0";
                }

                var lines = blockers.Select(blocker =>
                    $"- cause: {blocker.Category} | waiting {blocker.HoursWaiting:F1}h" +
                    (blocker.BreachesSla ? " | SLA BREACHED" : string.Empty));

                // The number too, because an answer may only contain figures that were looked up.
                return $"Open blockers: {blockers.Count}\n{string.Join('\n', lines)}";
            },
            name: "get_open_blockers",
            description: "Lists blockers that are still unresolved, longest waiting first, with their root cause and whether they have breached SLA. Titles are withheld: refer the user to the Blocker page for them."),

        AIFunctionFactory.Create(
            async (CancellationToken cancellationToken) =>
            {
                var portfolio = await retriever.BuildPortfolioContextAsync(cancellationToken);

                var completionRate = portfolio.TotalWorkItems > 0
                    ? $"{portfolio.CompletedItems / (double)portfolio.TotalWorkItems * 100:F0}%"
                    : "not measurable";

                return $"""
                    Sprints recorded: {portfolio.SprintsCount}
                    Work items: {portfolio.CompletedItems} of {portfolio.TotalWorkItems} complete ({completionRate})
                    Story points delivered in total: {portfolio.TotalStoryPoints}
                    Defects that escaped to production: {portfolio.EscapedDefects}
                    Blockers: {portfolio.ResolvedBlockers} resolved, {portfolio.ActiveBlockers} still open
                    Tech talks delivered: {portfolio.TotalTechTalks}
                    """;
            },
            name: "get_delivery_trends",
            description: "Returns cumulative delivery, quality and blocker figures across every sprint this squad has run. Use for trend or history questions.")
    ];
}
