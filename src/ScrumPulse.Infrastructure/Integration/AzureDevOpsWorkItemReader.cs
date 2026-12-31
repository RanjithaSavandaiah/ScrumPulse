namespace ScrumPulse.Infrastructure.Integration;

using System.Text.Json;
using Microsoft.Extensions.Logging;
using ScrumPulse.Application.Integration;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;

/// <summary>
/// Reads work items in three steps: WIQL for the ids, a batch for the fields, and the updates of each item for
/// the state changes. The last one is slow, so it is capped.
/// </summary>
internal sealed class AzureDevOpsWorkItemReader(AzureDevOpsApi api, BoardConnection connection, ILogger logger)
{
    /// <summary>Azure DevOps rejects a batch of more than 200 ids.</summary>
    private const int MaxBatchSize = 200;

    // More than this takes too long for somebody waiting for the sync.
    private const int MaxHistoryLookups = 150;

    // System.Description is left out on purpose, people paste passwords and customer data there.
    private static readonly string[] ItemFields =
    [
        "System.Id",
        "System.Title",
        "System.WorkItemType",
        "System.State",
        "System.AssignedTo",
        "System.IterationPath",
        "System.CreatedDate",
        "System.Parent",
        "Microsoft.VSTS.Common.Priority",
        "Microsoft.VSTS.Common.ActivatedDate",
        "Microsoft.VSTS.Common.ClosedDate",
        "Microsoft.VSTS.Scheduling.StoryPoints",
        "Microsoft.VSTS.Scheduling.OriginalEstimate"
    ];

    private static readonly string[] ParentFields = ["System.Id", "System.WorkItemType", "System.State"];

    public async Task<IReadOnlyList<ImportedWorkItem>> ReadAsync(
        IReadOnlyCollection<string> rosterIdentities,
        DateTime? changedSince,
        CancellationToken cancellationToken)
    {
        var mapping = BoardStateMapping.FromJson(connection.StateMappingJson);
        var workItemIds = await QueryWorkItemIdsAsync(rosterIdentities, changedSince, cancellationToken);
        List<ImportedWorkItem> imported = [with(capacity: workItemIds.Count)];
        var historyBudget = MaxHistoryLookups;
        var iterations = workItemIds.Count == 0 ? [] : await FetchIterationsAsync(cancellationToken);

        foreach (var idBatch in workItemIds.Chunk(MaxBatchSize))
        {
            var batch = await FetchFieldsAsync(idBatch, ItemFields, cancellationToken);
            var parents = await FetchParentsAsync(batch, cancellationToken);

            foreach (var (workItemId, fields) in batch)
            {
                // Items after the limit are imported without stage dates.
                var timeline = historyBudget-- > 0
                    ? await BuildTimelineAsync(workItemId, mapping, cancellationToken)
                    : new StageTimeline();

                imported.Add(MapToImportedWorkItem(workItemId, fields, timeline, mapping, parents, iterations));
            }
        }

        return imported;
    }

    private async Task<IReadOnlyList<int>> QueryWorkItemIdsAsync(
        IReadOnlyCollection<string> rosterIdentities,
        DateTime? changedSince,
        CancellationToken cancellationToken)
    {
        var conditions = new List<string>
        {
            $"[System.TeamProject] = '{EscapeWiqlLiteral(connection.ProjectName)}'"
        };

        if (!string.IsNullOrWhiteSpace(connection.TeamOrAreaPath))
        {
            conditions.Add($"[System.AreaPath] UNDER '{EscapeWiqlLiteral(connection.TeamOrAreaPath)}'");
        }

        if (changedSince is { } since)
        {
            conditions.Add($"[System.ChangedDate] >= '{since:yyyy-MM-dd}'");
        }

        // Azure DevOps rejects an empty IN clause, so an empty roster means no filter. The sync service checks for it earlier.
        if (connection.AssigneeFilter == BoardAssigneeFilter.RosterMembersOnly &&
            rosterIdentities.Count > 0)
        {
            var identityList = string.Join(
                ", ",
                rosterIdentities
                    .Where(identity => !string.IsNullOrWhiteSpace(identity))
                    .Select(identity => $"'{EscapeWiqlLiteral(identity.Trim())}'"));

            if (!string.IsNullOrEmpty(identityList))
            {
                conditions.Add($"[System.AssignedTo] IN ({identityList})");
            }
        }

        var wiql = $"SELECT [System.Id] FROM WorkItems WHERE {string.Join(" AND ", conditions)} " +
                   "ORDER BY [System.ChangedDate] DESC";

        using var response = await api.PostAsync($"{api.ProjectUrl}/_apis/wit/wiql", new { query = wiql }, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            // Only the status, the body can contain account details.
            logger.LogWarning(
                "Azure DevOps WIQL query returned {StatusCode}.",
                (int)response.StatusCode);

            return [];
        }

        var payload = await AzureDevOpsApi.ReadAsync<WiqlResponse>(response, cancellationToken);

        return payload?.WorkItems?.Select(reference => reference.Id).ToList() ?? [];
    }

    private async Task<IReadOnlyList<(int Id, Dictionary<string, JsonElement> Fields)>> FetchFieldsAsync(
        IReadOnlyList<int> workItemIds,
        string[] fields,
        CancellationToken cancellationToken)
    {
        var body = new { ids = workItemIds, fields };

        using var response = await api.PostAsync($"{api.OrganizationUrl}/_apis/wit/workitemsbatch", body, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning(
                "Azure DevOps work item batch returned {StatusCode}.",
                (int)response.StatusCode);

            return [];
        }

        var payload = await AzureDevOpsApi.ReadAsync<WorkItemBatchResponse>(response, cancellationToken);

        return payload?.Value?
            .Where(item => item.Fields is not null)
            .Select(item => (item.Id, item.Fields!))
            .ToList() ?? [];
    }

    /// <summary>Only the type and state, because a parent can belong to somebody outside the squad.</summary>
    private async Task<Dictionary<int, Dictionary<string, JsonElement>>> FetchParentsAsync(
        IReadOnlyList<(int Id, Dictionary<string, JsonElement> Fields)> items,
        CancellationToken cancellationToken)
    {
        int[] parentIds = [.. items.Select(item => ReadInt(item.Fields, "System.Parent")).OfType<int>().Distinct()];

        return parentIds.Length == 0
            ? []
            : (await FetchFieldsAsync(parentIds, ParentFields, cancellationToken)).ToDictionary(parent => parent.Id, parent => parent.Fields);
    }

    /// <summary>Start and end of each sprint, by its path. An iteration that contains others is a release, not a sprint.</summary>
    private async Task<Dictionary<string, IterationDates>> FetchIterationsAsync(CancellationToken cancellationToken)
    {
        Dictionary<string, IterationDates> dates = [with(StringComparer.OrdinalIgnoreCase)];

        using var response = await api.GetAsync($"{api.ProjectUrl}/_apis/wit/classificationnodes/Iterations?$depth=10", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return dates;
        }

        if (await AzureDevOpsApi.ReadAsync<IterationNode>(response, cancellationToken) is { } root)
        {
            Collect(root, root.Name);
        }

        return dates;

        void Collect(IterationNode node, string path)
        {
            if (node.Children is null or [] && node.Attributes is { StartDate: { } start, FinishDate: { } finish })
            {
                dates[path] = new IterationDates(start.ToUniversalTime(), finish.ToUniversalTime());
            }

            foreach (var child in node.Children ?? [])
            {
                Collect(child, $"{path}\\{child.Name}");
            }
        }
    }

    private readonly record struct IterationDates(DateTime Start, DateTime End);

    /// <summary>Uses updates instead of revisions, which would return a full copy of the item for each change.</summary>
    private async Task<StageTimeline> BuildTimelineAsync(
        int workItemId,
        BoardStateMapping mapping,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await api.GetAsync($"{api.OrganizationUrl}/_apis/wit/workItems/{workItemId}/updates", cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return new StageTimeline();
            }

            var payload = await AzureDevOpsApi.ReadAsync<WorkItemUpdatesResponse>(response, cancellationToken);

            var stateChanges = payload?.Value?
                .Where(update => update.Fields is not null)
                .Select(ReadStateChange)
                .Where(change => change is not null)
                .Select(change => change!.Value)
                .ToList() ?? [];

            return StageTimelineBuilder.Build(stateChanges, mapping);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The rest of the sync goes on.
            logger.LogDebug(exception, "Could not read history for work item {WorkItemId}.", workItemId);
            return new StageTimeline();
        }
    }

    private static BoardStateChange? ReadStateChange(WorkItemUpdate update)
    {
        if (update.Fields is null ||
            !update.Fields.TryGetValue("System.State", out var stateChange) ||
            stateChange.NewValue is null)
        {
            return null;
        }

        // Older items have no ChangedDate on early revisions.
        var changedAt = ReadDate(update.Fields, "System.ChangedDate") ?? update.RevisedDate;

        return changedAt is null
            ? null
            : new BoardStateChange(stateChange.NewValue.ToString() ?? string.Empty, changedAt.Value);
    }

    private static DateTime? ReadDate(Dictionary<string, FieldChange> fields, string fieldName) =>
        fields.TryGetValue(fieldName, out var change) &&
        change.NewValue is not null &&
        DateTime.TryParse(change.NewValue.ToString(), out var parsed)
            ? parsed.ToUniversalTime()
            : null;

    private ImportedWorkItem MapToImportedWorkItem(
        int workItemId,
        Dictionary<string, JsonElement> fields,
        StageTimeline timeline,
        BoardStateMapping mapping,
        Dictionary<int, Dictionary<string, JsonElement>> parents,
        Dictionary<string, IterationDates> iterations)
    {
        var boardState = ReadString(fields, "System.State");
        var status = mapping.Resolve(boardState) ?? WorkItemStatus.Backlog;
        var iterationPath = ReadString(fields, "System.IterationPath");
        IterationDates? iteration = iterationPath is not null && iterations.TryGetValue(iterationPath, out var dates) ? dates : null;

        var parentId = ReadInt(fields, "System.Parent");
        var parentKey = parentId is null ? null : $"AB#{parentId}";
        var parent = parentId is { } id ? parents.GetValueOrDefault(id) : null;
        var parentState = parent is null ? null : ReadString(parent, "System.State");

        return new ImportedWorkItem
        {
            ExternalId = workItemId.ToString(),
            Key = $"AB#{workItemId}",
            Title = ResolveTitle(workItemId, fields),
            Description = string.Empty,
            ExternalUrl = $"{api.ProjectUrl}/_workitems/edit/{workItemId}",
            Type = MapWorkItemType(ReadString(fields, "System.WorkItemType")),

            // Unknown states show as Backlog and are reported by name.
            Status = status,
            BoardState = boardState,

            Priority = MapPriority(ReadInt(fields, "Microsoft.VSTS.Common.Priority")),
            StoryPoints = (int)Math.Round(ReadDouble(fields, "Microsoft.VSTS.Scheduling.StoryPoints") ?? 0),
            AssignedToDisplayName = ReadAssignedTo(fields),
            IterationPath = iterationPath,
            IterationStart = iteration?.Start,
            IterationEnd = iteration?.End,
            EstimatedHours = ReadDouble(fields, "Microsoft.VSTS.Scheduling.OriginalEstimate"),
            ParentKey = parentKey,
            ParentType = parent is null ? null : MapWorkItemType(ReadString(parent, "System.WorkItemType")),
            ParentStatus = parent is null ? null : mapping.Resolve(parentState) ?? WorkItemStatus.Backlog,
            ParentBoardState = parentState,
            TitleFingerprint = ReadString(fields, "System.Title") is { } title ? TitleFingerprint.Of(parentKey, title) : null,
            CreatedAtUtc = ReadDateField(fields, "System.CreatedDate") ?? DateTime.UtcNow,
            Timeline = AddKnownDates(timeline, status, fields)
        };
    }

    /// <summary>The history of older items is not read, but their first and last date are known.</summary>
    private static StageTimeline AddKnownDates(StageTimeline timeline, WorkItemStatus status, Dictionary<string, JsonElement> fields) => new()
    {
        PickedUpAtUtc = timeline.PickedUpAtUtc ?? ReadDateField(fields, "Microsoft.VSTS.Common.ActivatedDate"),
        PrCreatedAtUtc = timeline.PrCreatedAtUtc,
        PrApprovedAtUtc = timeline.PrApprovedAtUtc,
        PrMergedAtUtc = timeline.PrMergedAtUtc,
        QaStartedAtUtc = timeline.QaStartedAtUtc,
        CompletedAtUtc = timeline.CompletedAtUtc
            ?? (status == WorkItemStatus.Done ? ReadDateField(fields, "Microsoft.VSTS.Common.ClosedDate") : null),
        UnmappedStates = timeline.UnmappedStates
    };

    /// <summary>By default only the board reference is kept, not the client's wording.</summary>
    private string ResolveTitle(int workItemId, Dictionary<string, JsonElement> fields)
    {
        var boardReference = $"AB#{workItemId}";

        if (connection.ContentPolicy == ContentSensitivityPolicy.MetricsOnly)
        {
            return boardReference;
        }

        var redactedTitle = SensitiveContentRedactor.Redact(ReadString(fields, "System.Title"));

        return string.IsNullOrWhiteSpace(redactedTitle)
            ? boardReference
            : $"{boardReference} {redactedTitle}";
    }

    // Empty fields are missing in the response.

    private static string? ReadString(Dictionary<string, JsonElement> fields, string name) =>
        fields.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static int? ReadInt(Dictionary<string, JsonElement> fields, string name) =>
        fields.TryGetValue(name, out var value) && value.TryGetInt32(out var parsed) ? parsed : null;

    private static double? ReadDouble(Dictionary<string, JsonElement> fields, string name) =>
        fields.TryGetValue(name, out var value) && value.TryGetDouble(out var parsed) ? parsed : null;

    private static DateTime? ReadDateField(Dictionary<string, JsonElement> fields, string name) =>
        fields.TryGetValue(name, out var value) && value.TryGetDateTime(out var parsed)
            ? parsed.ToUniversalTime()
            : null;

    // An object, or missing when nobody is assigned.
    private static string? ReadAssignedTo(Dictionary<string, JsonElement> fields) =>
        fields.TryGetValue("System.AssignedTo", out var value) &&
        value.ValueKind == JsonValueKind.Object &&
        value.TryGetProperty("displayName", out var displayName)
            ? displayName.GetString()
            : null;

    private static WorkItemType MapWorkItemType(string? azureDevOpsType) => azureDevOpsType switch
    {
        "Bug" => WorkItemType.Bug,
        "Task" => WorkItemType.TaskPbi,
        "User Story" or "Product Backlog Item" or "Requirement" => WorkItemType.UserStory,
        _ => WorkItemType.TaskPbi
    };

    private static PriorityLevel MapPriority(int? azureDevOpsPriority) => azureDevOpsPriority switch
    {
        1 => PriorityLevel.Critical,
        2 => PriorityLevel.High,
        3 => PriorityLevel.Medium,
        4 => PriorityLevel.Low,
        _ => PriorityLevel.Medium
    };

    /// <summary>WIQL escapes a quote by doubling it.</summary>
    private static string EscapeWiqlLiteral(string value) => value.Replace("'", "''");
}
