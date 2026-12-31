namespace ScrumPulse.Domain.Common;

using ScrumPulse.Domain.Enums;

public static class WorkItemValidator
{
    private const string AcceptanceCriteriaMarker = "**Acceptance Criteria (DoR):**";

    /// <summary>User stories need acceptance criteria.</summary>
    public static Invalid? ValidateAcceptanceCriteria(WorkItemType type, string? description)
    {
        if (type != WorkItemType.UserStory)
            return null;

        var index = description?.IndexOf(AcceptanceCriteriaMarker, StringComparison.OrdinalIgnoreCase) ?? -1;
        if (index >= 0)
        {
            var acContent = description![(index + AcceptanceCriteriaMarker.Length)..].Trim();
            if (!string.IsNullOrWhiteSpace(acContent))
                return null;
        }

        return new Invalid("Acceptance criteria is mandatory to add user story");
    }

    public static Invalid? ValidateTitle(string? title) =>
        string.IsNullOrWhiteSpace(title) ? new Invalid("Work item title is mandatory") : null;

    public static Invalid? Validate(string? title, WorkItemType type, string? description) =>
        ValidateTitle(title) ?? ValidateAcceptanceCriteria(type, description);
}
