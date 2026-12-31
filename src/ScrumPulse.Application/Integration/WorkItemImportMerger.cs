namespace ScrumPulse.Application.Integration;

using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;

/// <summary>Copies an imported item onto the stored one. Items created by hand are never changed.</summary>
public static class WorkItemImportMerger
{
    public enum MergeOutcome
    {
        Created,

        Updated,

        SkippedManualItem
    }

    /// <param name="utcNow">Injected so the sync timestamp is deterministic under test.</param>
    public static MergeOutcome Merge(
        WorkItem target,
        ImportedWorkItem imported,
        WorkItemOrigin origin,
        ContentSensitivityPolicy contentPolicy,
        bool isNewItem,
        DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(imported);

        // Another board can use the same number as an item somebody created here.
        if (!isNewItem && target.Origin == WorkItemOrigin.Manual)
        {
            return MergeOutcome.SkippedManualItem;
        }

        target.Origin = origin;
        target.ExternalId = imported.ExternalId;
        target.Key = imported.Key;
        target.Type = imported.Type;
        target.Status = imported.Status;
        target.Priority = imported.Priority;
        target.StoryPoints = imported.StoryPoints;
        target.BoardState = imported.BoardState;
        target.LastSyncedAtUtc = utcNow;
        target.TitleFingerprint = imported.TitleFingerprint ?? target.TitleFingerprint;

        ApplyContent(target, imported, contentPolicy);

        // In a file an empty value only means that it was not exported.
        var canClearExistingValues = origin == WorkItemOrigin.AzureDevOps;
        ApplyTimeline(target, imported.Timeline, canClearExistingValues);

        if (canClearExistingValues || imported.EstimatedHours is not null)
        {
            target.EstimatedHours = imported.EstimatedHours;
        }

        if (canClearExistingValues || imported.ParentKey is not null)
        {
            target.ParentKey = imported.ParentKey;
            target.ParentType = imported.ParentType;
            target.ParentStatus = imported.ParentStatus;
            target.ParentBoardState = imported.ParentBoardState;
        }

        // The date of the import would distort the pickup time.
        if (imported.CreatedAtUtc != default)
        {
            target.CreatedAtUtc = imported.CreatedAtUtc;
        }

        return isNewItem ? MergeOutcome.Created : MergeOutcome.Updated;
    }

    private static void ApplyContent(
        WorkItem target,
        ImportedWorkItem imported,
        ContentSensitivityPolicy contentPolicy)
    {
        switch (contentPolicy)
        {
            case ContentSensitivityPolicy.MetricsOnly:
                target.Title = imported.Key;
                target.Description = string.Empty;

                // The address contains the name of the client.
                target.ExternalUrl = null;
                break;

            case ContentSensitivityPolicy.RedactedTitles:
                target.Title = SensitiveContentRedactor.Redact(imported.Title, MaximumTitleLength) ?? imported.Key;
                target.Description = string.Empty;
                target.ExternalUrl = imported.ExternalUrl;
                break;

            case ContentSensitivityPolicy.RedactedTitlesAndDescriptions:
                target.Title = SensitiveContentRedactor.Redact(imported.Title, MaximumTitleLength) ?? imported.Key;
                target.Description = SensitiveContentRedactor.Redact(imported.Description) ?? string.Empty;
                target.ExternalUrl = imported.ExternalUrl;
                break;

            default:
                // Unknown policies are treated as the strictest one.
                target.Title = imported.Key;
                target.Description = string.Empty;
                target.ExternalUrl = null;
                break;
        }

        if (target.Title.Length > MaximumTitleLength)
        {
            target.Title = target.Title[..MaximumTitleLength];
        }
    }

    /// <summary>Length of the column.</summary>
    private const int MaximumTitleLength = 300;

    private static void ApplyTimeline(WorkItem target, StageTimeline timeline, bool canClearExistingValues)
    {
        target.PickedUpAtUtc = Choose(target.PickedUpAtUtc, timeline.PickedUpAtUtc, canClearExistingValues);
        target.PrCreatedAtUtc = Choose(target.PrCreatedAtUtc, timeline.PrCreatedAtUtc, canClearExistingValues);
        target.PrApprovedAtUtc = Choose(target.PrApprovedAtUtc, timeline.PrApprovedAtUtc, canClearExistingValues);
        target.PrMergedAtUtc = Choose(target.PrMergedAtUtc, timeline.PrMergedAtUtc, canClearExistingValues);
        target.QaStartedAtUtc = Choose(target.QaStartedAtUtc, timeline.QaStartedAtUtc, canClearExistingValues);
        target.CompletedAtUtc = Choose(target.CompletedAtUtc, timeline.CompletedAtUtc, canClearExistingValues);
    }

    private static DateTime? Choose(DateTime? existing, DateTime? incoming, bool canClearExistingValues) =>
        canClearExistingValues ? incoming : incoming ?? existing;
}
