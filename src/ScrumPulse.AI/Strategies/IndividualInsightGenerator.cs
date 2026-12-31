namespace ScrumPulse.AI.Strategies;

using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;

public class IndividualInsightGenerator : IInsightGenerator
{
    private const double ReviewTargetHours = 6;
    private const double ManyLeaveDays = 3;

        public string Level => "Individual";

    public AiSuggestionResponse Generate(InsightContext context)
    {
        if (context.TotalAssigned == 0 && context.StandupCount == 0 && context.HappinessIndex == 0)
        {
            return new AiSuggestionResponse(
                Level,
                context.MemberName ?? "Team member",
                "Something to prepare a 1:1 with, once there are work items, standups or reviews.",
                [$"Nothing has been recorded for {context.MemberName} yet."],
                ["Plan a first 1:1."],
                IInsightGenerator.NoData,
                DateTime.UtcNow);
        }

        // Zero means that there is no review yet.
        var isRated = context.HappinessIndex > 0;
        var isUnhappy = isRated && context.HappinessIndex < Monthly1on1Feedback.LowHappinessThreshold;
        var waitsForReviews = context.AvgReviewLatencyHours > ReviewTargetHours;

        List<string> findings =
        [
            $"{context.CompletedItems} of {context.TotalAssigned} work items are done, {context.TotalStoryPoints} story points in total. Development took {context.AvgDevCycleHours:0.#}h on average.",
            $"Pull requests waited {context.AvgReviewLatencyHours:0.#}h for a review on average. The target is {ReviewTargetHours}h.",
            $"{context.StandupCount} standups, {context.TotalLeaveDays:0.#} days of leave, {context.TechTalksGiven} tech talks and {context.KudosReceived} kudos.",
            isRated
                ? $"Last review: {context.SmRating}/5 from the Scrum Master, happiness {context.HappinessIndex}/5."
                : "There is no 1:1 review yet."
        ];

        List<string> recommendations =
        [
            string.IsNullOrWhiteSpace(context.LastActionItems)
                ? "Agree on one thing to work on until the next 1:1."
                : $"Ask about the last action item: \"{context.LastActionItems}\"."
        ];
        if (isUnhappy) recommendations.Add("Start with how things are going, not with the figures. Is it too much work?");
        if (waitsForReviews) recommendations.Add("Agree in the squad on a fixed time for reviews.");
        if (context.TotalLeaveDays > ManyLeaveDays) recommendations.Add("Plan less for this person around the leave.");

        return new AiSuggestionResponse(
            Level,
            context.MemberName ?? "Team member",
            "Something to prepare a 1:1 with.",
            findings,
            recommendations,
            isUnhappy ? "Medium" : "Low",
            DateTime.UtcNow);
    }
}
