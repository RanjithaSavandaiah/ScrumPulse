namespace ScrumPulse.AI.Strategies;

using ScrumPulse.Application.DTOs;

public class SprintInsightGenerator : IInsightGenerator
{
        public string Level => "Project";

    public AiSuggestionResponse Generate(InsightContext context)
    {
        if (context.CommittedPoints == 0 && context.DeliveredPoints == 0 && context.ActiveBlockers == 0)
        {
            return new AiSuggestionResponse(
                Level,
                context.SprintName ?? "This sprint",
                "Shows how the sprint is going once it has work items with story points.",
                ["This sprint has no story points yet."],
                ["Add the work items the squad has committed to, and estimate them."],
                IInsightGenerator.NoData,
                DateTime.UtcNow);
        }

        var sayDo = context.CommittedPoints > 0 ? 100 * context.DeliveredPoints / context.CommittedPoints : 0;

        List<string> findings =
        [
            $"{context.DeliveredPoints} of {context.CommittedPoints} story points are delivered ({sayDo}%).",
            context.ActiveBlockers == 0 ? "No blockers are open." : $"{context.ActiveBlockers} blockers are open.",
            $"The squad has {context.TotalLeaveDays:0.#} days of leave in this sprint."
        ];

        List<string> recommendations = [];
        if (context.ActiveBlockers > 0) recommendations.Add("Ask today who can solve the open blockers, and until when.");
        if (context.TotalLeaveDays > 0) recommendations.Add("Check whether the commitment still fits, because of the leave.");
        if (recommendations.Count == 0) recommendations.Add("Nothing stands out. Check in the standup whether the sprint goal is still realistic.");

        return new AiSuggestionResponse(
            Level,
            context.SprintName ?? "This sprint",
            "Calculated from story points, leave and blockers.",
            findings,
            recommendations,
            context.ActiveBlockers > 2 ? "High" : context.ConfidenceScore < 7 ? "Medium" : "Low",
            DateTime.UtcNow);
    }
}
