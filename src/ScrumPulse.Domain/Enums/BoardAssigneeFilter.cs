namespace ScrumPulse.Domain.Enums;

/// <summary>Which items of a board are imported.</summary>
public enum BoardAssigneeFilter
{
    /// <summary>Only items of people on the roster. The right choice for a project shared with others.</summary>
    RosterMembersOnly = 0,

    /// <summary>Everything under the area path.</summary>
    EveryoneInAreaPath = 1
}
