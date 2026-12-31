namespace ScrumPulse.Application.Integration;

using ScrumPulse.Domain.Enums;

// Used by the sync and the file import.
public sealed record ImportedWorkItem
{
    public required string ExternalId { get; init; }

    public required string Key { get; init; }

    public required string Title { get; init; }

    public string Description { get; init; } = string.Empty;

    public string? ExternalUrl { get; init; }

    public WorkItemType Type { get; init; } = WorkItemType.UserStory;

    public WorkItemStatus Status { get; init; } = WorkItemStatus.Backlog;

    public PriorityLevel Priority { get; init; } = PriorityLevel.Medium;

    public int StoryPoints { get; init; }

    public string? AssignedToDisplayName { get; init; }

    public string? IterationPath { get; init; }

    /// <summary>Dates of the iteration. A sprint that does not exist yet is created from them.</summary>
    public DateTime? IterationStart { get; init; }

    public DateTime? IterationEnd { get; init; }

    public double? EstimatedHours { get; init; }

    public string? ParentKey { get; init; }

    public WorkItemType? ParentType { get; init; }

    public WorkItemStatus? ParentStatus { get; init; }

    public string? ParentBoardState { get; init; }

    public string? TitleFingerprint { get; init; }

    public DateTime CreatedAtUtc { get; init; }

    // Mostly empty for files, they have no history.
    public StageTimeline Timeline { get; init; } = new();

    /// <summary>Needed to report unmapped columns by name.</summary>
    public string? BoardState { get; init; }
}
