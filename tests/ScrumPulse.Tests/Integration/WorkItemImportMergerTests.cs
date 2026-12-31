namespace ScrumPulse.Tests.Integration;

using ScrumPulse.Application.Integration;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using Xunit;

public class WorkItemImportMergerTests
{
    private static readonly DateTime SyncedAt = new(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime BoardCreatedAt = new(2026, 9, 14, 8, 30, 0, DateTimeKind.Utc);

    private static ImportedWorkItem Imported(
        string externalId = "4182",
        string? title = "Fix the checkout totals for Contoso",
        string description = "Repro steps live in the ticket.",
        string? externalUrl = "https://dev.azure.com/contoso/_workitems/edit/4182",
        DateTime createdAtUtc = default,
        StageTimeline? timeline = null) =>
        new()
        {
            ExternalId = externalId,
            Key = $"AB#{externalId}",
            Title = title ?? $"AB#{externalId}",
            Description = description,
            ExternalUrl = externalUrl,
            Type = WorkItemType.Bug,
            Status = WorkItemStatus.InProgress,
            Priority = PriorityLevel.High,
            StoryPoints = 5,
            CreatedAtUtc = createdAtUtc,
            BoardState = "Active",
            Timeline = timeline ?? new StageTimeline()
        };

    [Fact]
    public void Merge_LeavesAManuallyCreatedItemUntouched()
    {
        var stored = new WorkItem
        {
            Origin = WorkItemOrigin.Manual,
            Key = "SP-9",
            Title = "Written here by the Scrum Master",
            StoryPoints = 13
        };

        var outcome = WorkItemImportMerger.Merge(
            stored,
            Imported(),
            WorkItemOrigin.AzureDevOps,
            ContentSensitivityPolicy.RedactedTitles,
            isNewItem: false,
            SyncedAt);

        Assert.Equal(WorkItemImportMerger.MergeOutcome.SkippedManualItem, outcome);
        Assert.Equal("SP-9", stored.Key);
        Assert.Equal("Written here by the Scrum Master", stored.Title);
        Assert.Equal(13, stored.StoryPoints);
        Assert.Equal(WorkItemOrigin.Manual, stored.Origin);
    }

    [Fact]
    public void Merge_ReportsCreated_ForAnItemTheBoardHasNotSentBefore()
    {
        var stored = new WorkItem();

        var outcome = WorkItemImportMerger.Merge(
            stored,
            Imported(),
            WorkItemOrigin.AzureDevOps,
            ContentSensitivityPolicy.MetricsOnly,
            isNewItem: true,
            SyncedAt);

        Assert.Equal(WorkItemImportMerger.MergeOutcome.Created, outcome);
        Assert.Equal("4182", stored.ExternalId);
        Assert.Equal(WorkItemOrigin.AzureDevOps, stored.Origin);
        Assert.Equal(SyncedAt, stored.LastSyncedAtUtc);
    }

    [Fact]
    public void Merge_ReportsUpdated_AndRefreshesAnItemTheBoardAlreadyOwns()
    {
        var stored = new WorkItem
        {
            Origin = WorkItemOrigin.AzureDevOps,
            ExternalId = "4182",
            Status = WorkItemStatus.Backlog,
            StoryPoints = 2
        };

        var outcome = WorkItemImportMerger.Merge(
            stored,
            Imported(),
            WorkItemOrigin.AzureDevOps,
            ContentSensitivityPolicy.MetricsOnly,
            isNewItem: false,
            SyncedAt);

        Assert.Equal(WorkItemImportMerger.MergeOutcome.Updated, outcome);
        Assert.Equal(WorkItemStatus.InProgress, stored.Status);
        Assert.Equal(5, stored.StoryPoints);
        Assert.Equal("Active", stored.BoardState);
    }

    [Fact]
    public void Merge_UnderMetricsOnly_StoresTheReferenceAndNoClientText()
    {
        var stored = new WorkItem();

        WorkItemImportMerger.Merge(
            stored,
            Imported(),
            WorkItemOrigin.AzureDevOps,
            ContentSensitivityPolicy.MetricsOnly,
            isNewItem: true,
            SyncedAt);

        Assert.Equal("AB#4182", stored.Title);
        Assert.Equal(string.Empty, stored.Description);
        Assert.Null(stored.ExternalUrl);
    }

    [Fact]
    public void Merge_UnderRedactedTitles_KeepsATitleButStillDropsTheDescription()
    {
        var stored = new WorkItem();

        WorkItemImportMerger.Merge(
            stored,
            Imported(title: "Checkout totals wrong for large baskets"),
            WorkItemOrigin.AzureDevOps,
            ContentSensitivityPolicy.RedactedTitles,
            isNewItem: true,
            SyncedAt);

        Assert.Equal("Checkout totals wrong for large baskets", stored.Title);
        Assert.Equal(string.Empty, stored.Description);
        Assert.Equal("https://dev.azure.com/contoso/_workitems/edit/4182", stored.ExternalUrl);
    }

    [Fact]
    public void Merge_UnderRedactedTitlesAndDescriptions_CarriesBothThroughTheRedactor()
    {
        var stored = new WorkItem();

        WorkItemImportMerger.Merge(
            stored,
            Imported(
                title: "Basket total is out by a penny",
                description: "Seen on build 4.2; the rounding runs before VAT."),
            WorkItemOrigin.AzureDevOps,
            ContentSensitivityPolicy.RedactedTitlesAndDescriptions,
            isNewItem: true,
            SyncedAt);

        Assert.Equal("Basket total is out by a penny", stored.Title);
        Assert.Contains("rounding runs before VAT", stored.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void Merge_FallsBackToTheStrictestPolicy_WhenTheEnumValueIsUnrecognised()
    {
        var stored = new WorkItem();

        WorkItemImportMerger.Merge(
            stored,
            Imported(title: "Contoso renewal blocked by billing"),
            WorkItemOrigin.AzureDevOps,
            (ContentSensitivityPolicy)99,
            isNewItem: true,
            SyncedAt);

        Assert.Equal("AB#4182", stored.Title);
        Assert.Equal(string.Empty, stored.Description);
        Assert.Null(stored.ExternalUrl);
    }

    [Fact]
    public void Merge_TruncatesATitleThatWouldNotFitTheColumn()
    {
        var stored = new WorkItem();

        WorkItemImportMerger.Merge(
            stored,
            Imported(title: string.Join(" ", Enumerable.Repeat("feature", 70))),
            WorkItemOrigin.AzureDevOps,
            ContentSensitivityPolicy.RedactedTitles,
            isNewItem: true,
            SyncedAt);

        Assert.Equal(300, stored.Title.Length);
    }

    [Fact]
    public void Merge_FromALiveSync_ClearsAStageTimestampTheBoardNoLongerReports()
    {
        var stored = new WorkItem
        {
            Origin = WorkItemOrigin.AzureDevOps,
            PrCreatedAtUtc = new DateTime(2026, 9, 20, 10, 0, 0, DateTimeKind.Utc)
        };

        WorkItemImportMerger.Merge(
            stored,
            Imported(timeline: new StageTimeline { PickedUpAtUtc = BoardCreatedAt }),
            WorkItemOrigin.AzureDevOps,
            ContentSensitivityPolicy.MetricsOnly,
            isNewItem: false,
            SyncedAt);

        Assert.Null(stored.PrCreatedAtUtc);
        Assert.Equal(BoardCreatedAt, stored.PickedUpAtUtc);
    }

    [Fact]
    public void Merge_FromAFileImport_NeverErasesAStageTimestampAnEarlierSyncEstablished()
    {
        var measured = new DateTime(2026, 9, 20, 10, 0, 0, DateTimeKind.Utc);

        var stored = new WorkItem
        {
            Origin = WorkItemOrigin.AzureDevOps,
            PrCreatedAtUtc = measured,
            PrApprovedAtUtc = measured.AddHours(6)
        };

        WorkItemImportMerger.Merge(
            stored,
            Imported(timeline: new StageTimeline()),
            WorkItemOrigin.FileImport,
            ContentSensitivityPolicy.MetricsOnly,
            isNewItem: false,
            SyncedAt);

        Assert.Equal(measured, stored.PrCreatedAtUtc);
        Assert.Equal(measured.AddHours(6), stored.PrApprovedAtUtc);
    }

    [Fact]
    public void Merge_FromAFileImport_StillFillsAStageTimestampThatWasMissing()
    {
        var stored = new WorkItem { Origin = WorkItemOrigin.FileImport };
        var closedAt = new DateTime(2026, 9, 28, 16, 45, 0, DateTimeKind.Utc);

        WorkItemImportMerger.Merge(
            stored,
            Imported(timeline: new StageTimeline { CompletedAtUtc = closedAt }),
            WorkItemOrigin.FileImport,
            ContentSensitivityPolicy.MetricsOnly,
            isNewItem: false,
            SyncedAt);

        Assert.Equal(closedAt, stored.CompletedAtUtc);
    }

    [Fact]
    public void Merge_TakesTheCreationDateFromTheBoard()
    {
        // Pickup time counts from the creation on the board, not from the import.
        var stored = new WorkItem { CreatedAtUtc = SyncedAt };

        WorkItemImportMerger.Merge(
            stored,
            Imported(createdAtUtc: BoardCreatedAt),
            WorkItemOrigin.AzureDevOps,
            ContentSensitivityPolicy.MetricsOnly,
            isNewItem: true,
            SyncedAt);

        Assert.Equal(BoardCreatedAt, stored.CreatedAtUtc);
    }

    [Fact]
    public void Merge_KeepsTheStoredCreationDate_WhenTheImportCarriesNone()
    {
        // Writing default(DateTime) would date every such item to year one and produce a
        // pickup latency measured in centuries.
        var existing = new DateTime(2026, 8, 1, 9, 0, 0, DateTimeKind.Utc);
        var stored = new WorkItem { Origin = WorkItemOrigin.AzureDevOps, CreatedAtUtc = existing };

        WorkItemImportMerger.Merge(
            stored,
            Imported(createdAtUtc: default),
            WorkItemOrigin.AzureDevOps,
            ContentSensitivityPolicy.MetricsOnly,
            isNewItem: false,
            SyncedAt);

        Assert.Equal(existing, stored.CreatedAtUtc);
    }

    [Theory]
    [InlineData(WorkItemOrigin.AzureDevOps, null)]
    [InlineData(WorkItemOrigin.FileImport, "AB#1")]
    public void AMissingParent_ClearsItOnlyWhenTheBoardSaysSo(WorkItemOrigin origin, string? expectedParent)
    {
        var stored = new WorkItem { Origin = origin, ParentKey = "AB#1", ParentType = WorkItemType.Bug, EstimatedHours = 4 };

        WorkItemImportMerger.Merge(stored, Imported(), origin, ContentSensitivityPolicy.MetricsOnly, isNewItem: false, SyncedAt);

        Assert.Equal((expectedParent, expectedParent is null ? null : (double?)4), (stored.ParentKey, stored.EstimatedHours));
    }
}
