namespace ScrumPulse.AI.Strategies;

using ScrumPulse.Application.DTOs;

public class CompanyInsightGenerator : IInsightGenerator
{
    private const string Title = "All sprints";

        public string Level => "Company";

    public AiSuggestionResponse Generate(InsightContext context)
    {
        if (context.SprintsCount == 0 && context.TotalWorkItems == 0)
        {
            return new AiSuggestionResponse(
                Level,
                Title,
                "Shows how the squad is doing once it has sprints and work items.",
                ["There are no sprints or work items yet."],
                ["Create a sprint and add the first work items."],
                IInsightGenerator.NoData,
                DateTime.UtcNow);
        }

        var defectRate = Percent(context.EscapedDefects, context.TotalWorkItems);

        List<string> findings =
        [
            $"{context.CompletedItems} of {context.TotalWorkItems} work items are done, {context.TotalStoryPoints} story points in total.",
            context.EscapedDefects == 0
                ? "No bugs were found in production."
                : $"{context.EscapedDefects} bugs were found in production, {defectRate}% of all work items.",
            context.TotalBlockers == 0
                ? "No blockers were recorded."
                : $"{context.ResolvedBlockers} of {context.TotalBlockers} blockers are resolved ({Percent(context.ResolvedBlockers, context.TotalBlockers)}%), {context.ActiveBlockers} are open.",
            $"{context.TotalTechTalks} tech talks and {context.TotalKudos} kudos so far."
        ];

        List<string> recommendations = [];
        if (context.ActiveBlockers > 0) recommendations.Add("Go through the open blockers together, the oldest one first.");
        if (context.EscapedDefects > 0) recommendations.Add("Look at the last bug from production. Which check would have caught it?");
        if (context.TotalTechTalks == 0) recommendations.Add("Ask who would like to give a short tech talk.");
        if (recommendations.Count == 0) recommendations.Add("Nothing stands out. Ask in the next retrospective what the figures don't show.");

        var risk = context.ActiveBlockers >= 3 || defectRate > 5 ? "High" : context.ActiveBlockers > 0 || defectRate > 2 ? "Medium" : "Low";

        return new AiSuggestionResponse(Level, Title, "Calculated from all recorded sprints.", findings, recommendations, risk, DateTime.UtcNow);
    }

    private static double Percent(int part, int total) => total == 0 ? 0 : Math.Round(100.0 * part / total, 1);
}
