namespace ScrumPulse.Infrastructure.Demo;

using ScrumPulse.Application.Integration;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;

/// <summary>
/// A made-up Azure DevOps board, so the sync can be shown without an account and without a call to anybody. It holds
/// what goes wrong on real boards: a column nobody has mapped, people from other squads, and a password in a title.
/// </summary>
internal sealed class DemoBoardClient(TimeProvider timeProvider) : IBoardSyncClient
{
    private readonly DemoCalendar _calendar = new(timeProvider.GetUtcNow().UtcDateTime);

    public Task<string?> TestConnectionAsync(BoardConnection connection, CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>(null);

    public Task<IReadOnlyList<ImportedWorkItem>> FetchWorkItemsAsync(
        BoardConnection connection,
        IReadOnlyCollection<string> rosterIdentities,
        DateTime? changedSince,
        CancellationToken cancellationToken = default)
    {
        var mapping = BoardStateMapping.FromJson(connection.StateMappingJson);

        IReadOnlyList<ImportedWorkItem> items =
        [
            .. new[]
            {
                Item(mapping, 5101, "Export all invoices of a month", "iron.man@example.com", 5, ("New", 0.5), ("Active", 1.2), ("Code Review", 3.1), ("Ready to Merge", 3.6), ("Merged", 3.7), ("Testing", 4.1), ("Closed", 5.3)),
                Item(mapping, 5102, "Search invoices by number", "ms.marvel@example.com", 3, ("New", 0.5), ("Active", 4.2), ("Code Review", 6.1)),
                Item(mapping, 5103, "Invoice in the language of the customer", "spider.man@example.com", 5, ("New", 0.5), ("Active", 3.0), ("Waiting for customer", 4.5)),
                Item(mapping, 5104, "Copy the settings, password=Winter2026! for ops@example-shop.com", "iron.man@example.com", 2, ("New", 2.0), ("Active", 5.5)),
                Item(mapping, 5105, "Address book for companies", null, 8, ("New", 1.0)),
                Item(mapping, 5106, "Discount for large orders", "loki@example-partner.com", 5, ("New", 0.5), ("Active", 2.0))
            }
            .Where(item => changedSince is null || item.ChangedAtUtc >= changedSince)
            .Where(item => connection.AssigneeFilter == BoardAssigneeFilter.EveryoneInAreaPath
                || (item.Work.AssignedToDisplayName is { } assignee && rosterIdentities.Contains(assignee, StringComparer.OrdinalIgnoreCase)))
            .Select(item => item.Work)
        ];

        return Task.FromResult(items);
    }

    public Task<IReadOnlyList<ImportedPullRequest>> FetchPullRequestsAsync(
        BoardConnection connection,
        IReadOnlyCollection<string> rosterIdentities,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ImportedPullRequest>>(
        [
            PullRequest(7301, "Export all invoices of a month", "iron.man@example.com", "spider.man@example.com", "completed", 3.1, 3.7, 8, 5, "Themes: TestCoverage, Performance"),
            PullRequest(7302, "Search invoices by number", "ms.marvel@example.com", "iron.man@example.com", "active", 6.1, null, 3, 1, "Themes: NamingAndReadability"),
            PullRequest(7303, "Discount for large orders", "loki@example-partner.com", null, "active", 4.0, null, 0, 0, string.Empty)
        ]);

    private (ImportedWorkItem Work, DateTime ChangedAtUtc) Item(BoardStateMapping mapping, int number, string title, string? assignee, int points, params (string State, double Day)[] history)
    {
        BoardStateChange[] changes = [.. history.Select(change => new BoardStateChange(change.State, _calendar.At(0, change.Day)))];
        var current = changes[^1].BoardState;

        return (new ImportedWorkItem
        {
            ExternalId = $"{number}",
            Key = $"AB#{number}",
            Title = title,
            ExternalUrl = $"https://dev.azure.com/example-shop/_workitems/edit/{number}",
            Status = mapping.Resolve(current) ?? WorkItemStatus.InProgress,
            BoardState = current,
            StoryPoints = points,
            EstimatedHours = points * 4,
            AssignedToDisplayName = assignee,
            IterationPath = @"Web Shop\Sprint 24",
            CreatedAtUtc = changes[0].ChangedAtUtc,
            Timeline = StageTimelineBuilder.Build(changes, mapping),
            TitleFingerprint = TitleFingerprint.Of(null, title)
        }, changes[^1].ChangedAtUtc);
    }

    private ImportedPullRequest PullRequest(int number, string title, string author, string? reviewer, string status, double created, double? closed, int comments, int useful, string summary) => new(
        $"{number}",
        $"{number}",
        title,
        $"https://dev.azure.com/example-shop/_git/web/pullrequest/{number}",
        author,
        author,
        reviewer,
        reviewer,
        _calendar.At(0, created),
        closed is { } day ? _calendar.At(0, day) : null,
        status,
        comments,
        useful,
        summary,
        []);
}
