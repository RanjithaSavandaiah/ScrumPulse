namespace ScrumPulse.Application.Integration;

using ScrumPulse.Domain.Enums;

public readonly record struct BoardStateChange(string BoardState, DateTime ChangedAtUtc);

/// <summary>When an item first reached each stage. Null means never.</summary>
public sealed class StageTimeline
{
    public DateTime? PickedUpAtUtc { get; init; }
    public DateTime? PrCreatedAtUtc { get; init; }
    public DateTime? PrApprovedAtUtc { get; init; }
    public DateTime? PrMergedAtUtc { get; init; }
    public DateTime? QaStartedAtUtc { get; init; }
    public DateTime? CompletedAtUtc { get; init; }

    public IReadOnlyList<string> UnmappedStates { get; init; } = [];
}

/// <summary>
/// Uses the first time an item entered a stage, so work that comes back from review keeps its full duration.
/// </summary>
public static class StageTimelineBuilder
{
    public static StageTimeline Build(
        IEnumerable<BoardStateChange> stateChanges,
        BoardStateMapping mapping)
    {
        // Azure DevOps does not guarantee the order.
        var orderedChanges = stateChanges
            .Where(change => !string.IsNullOrWhiteSpace(change.BoardState))
            .OrderBy(change => change.ChangedAtUtc)
            .ToList();

        var firstEntryByStage = new Dictionary<WorkItemStatus, DateTime>();
        List<string> observedStates = [with(capacity: orderedChanges.Count)];

        foreach (var change in orderedChanges)
        {
            observedStates.Add(change.BoardState);

            var stage = mapping.Resolve(change.BoardState);
            if (stage is null)
            {
                continue;
            }

            firstEntryByStage.TryAdd(stage.Value, change.ChangedAtUtc);
        }

        return new StageTimeline
        {
            PickedUpAtUtc = Lookup(firstEntryByStage, WorkItemStatus.InProgress),
            PrCreatedAtUtc = Lookup(firstEntryByStage, WorkItemStatus.PrCreated),
            PrApprovedAtUtc = Lookup(firstEntryByStage, WorkItemStatus.PrApproved),
            PrMergedAtUtc = Lookup(firstEntryByStage, WorkItemStatus.Merged),
            QaStartedAtUtc = Lookup(firstEntryByStage, WorkItemStatus.InQa),
            CompletedAtUtc = Lookup(firstEntryByStage, WorkItemStatus.Done),
            UnmappedStates = mapping.FindUnmappedStates(observedStates)
        };
    }

    private static DateTime? Lookup(
        Dictionary<WorkItemStatus, DateTime> firstEntryByStage,
        WorkItemStatus stage) =>
        firstEntryByStage.TryGetValue(stage, out var timestamp) ? timestamp : null;
}
