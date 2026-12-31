namespace ScrumPulse.Application.Integration;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;

/// <summary>Stores what a sync or a file brought in, and says what could not be matched.</summary>
internal sealed class ImportedItemWriter(IAppDbContext dbContext, TimeProvider timeProvider)
{
    /// <summary>
    /// Inserts or updates imported items and reports what could not be matched. Used by the sync and the file
    /// import.
    /// </summary>
    public async Task<BoardSyncResultDto> WriteAsync(
        IReadOnlyList<ImportedWorkItem> importedItems,
        BoardConnection connection,
        WorkItemOrigin origin,
        IReadOnlyList<TeamMember> rosterMembers,
        CancellationToken cancellationToken)
    {
        if (importedItems.Count == 0)
        {
            return new BoardSyncResultDto(0, 0, [], [], [], timeProvider.GetUtcNow().UtcDateTime);
        }

        var externalIds = importedItems
            .Select(item => item.ExternalId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        // One query for all items, a query per item is too slow on the free database.
        var existingItemsList = await dbContext.WorkItems
            .Where(item => item.ExternalId != null && externalIds.Contains(item.ExternalId))
            .ToListAsync(cancellationToken);

        var existingItems = existingItemsList
            .GroupBy(item => item.ExternalId!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        var allSprints = await dbContext.Sprints
            .Select(sprint => new { sprint.Id, sprint.Name, sprint.IsActive })
            .ToListAsync(cancellationToken);

        var sprintsByName = allSprints
            .GroupBy(sprint => sprint.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().Id, StringComparer.OrdinalIgnoreCase);

        AddMissingSprints(importedItems, sprintsByName, hasActiveSprint: allSprints.Exists(sprint => sprint.IsActive));

        var membersByName = RosterLookup.Build(rosterMembers);

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var createdCount = 0;
        var importedCount = 0;
        var skippedManualCount = 0;

        SortedSet<string> unmappedStates = [with(StringComparer.OrdinalIgnoreCase)];
        SortedSet<string> unmatchedAssignees = [with(StringComparer.OrdinalIgnoreCase)];
        List<string> warnings = [];

        foreach (var importedItem in importedItems)
        {
            var isNewItem = !existingItems.TryGetValue(importedItem.ExternalId, out var workItem);

            if (isNewItem)
            {
                workItem = new WorkItem();
                dbContext.WorkItems.Add(workItem);
            }

            var outcome = WorkItemImportMerger.Merge(
                workItem!,
                importedItem,
                origin,
                connection.ContentPolicy,
                isNewItem,
                utcNow);

            if (outcome == WorkItemImportMerger.MergeOutcome.SkippedManualItem)
            {
                skippedManualCount++;
                continue;
            }

            ResolveAssignee(workItem!, importedItem, membersByName, unmatchedAssignees);
            ResolveSprint(workItem!, importedItem, sprintsByName);

            foreach (var unmappedState in importedItem.Timeline.UnmappedStates)
            {
                unmappedStates.Add(unmappedState);
            }

            if (!string.IsNullOrWhiteSpace(importedItem.BoardState) &&
                importedItem.Status == WorkItemStatus.Backlog &&
                origin == WorkItemOrigin.AzureDevOps)
            {
                // Reported, because items in this column get no stage dates.
                unmappedStates.Add(importedItem.BoardState);
            }

            importedCount++;

            if (isNewItem)
            {
                createdCount++;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        if (skippedManualCount > 0)
        {
            warnings.Add(
                $"{skippedManualCount} item(s) were left untouched because they were created " +
                "here by hand. Delete them if the board should own them instead.");
        }

        return new BoardSyncResultDto(
            importedCount,
            createdCount,
            [.. unmappedStates],
            [.. unmatchedAssignees],
            warnings,
            utcNow);
    }

    /// <summary>Unknown people stay unassigned. A guess would put work on the wrong person's record.</summary>
    private static void ResolveAssignee(
        WorkItem workItem,
        ImportedWorkItem importedItem,
        IReadOnlyDictionary<string, Guid> membersByName,
        SortedSet<string> unmatchedAssignees)
    {
        if (string.IsNullOrWhiteSpace(importedItem.AssignedToDisplayName))
        {
            workItem.AssigneeId = null;
            return;
        }

        if (membersByName.TryGetValue(importedItem.AssignedToDisplayName.Trim(), out var memberId))
        {
            workItem.AssigneeId = memberId;
            return;
        }

        workItem.AssigneeId = null;
        unmatchedAssignees.Add(importedItem.AssignedToDisplayName.Trim());
    }

    /// <summary>Iterations with dates become sprints, so nobody has to enter a year of them by hand.</summary>
    private void AddMissingSprints(IReadOnlyList<ImportedWorkItem> importedItems, Dictionary<string, Guid> sprintsByName, bool hasActiveSprint)
    {
        var today = timeProvider.GetUtcNow().UtcDateTime.Date;

        foreach (var item in importedItems)
        {
            if (item is not { IterationPath: { } path, IterationStart: { } start, IterationEnd: { } end }) continue;

            var name = LastPartOf(path);
            if (sprintsByName.ContainsKey(name)) continue;

            var sprint = new Sprint
            {
                Name = name,
                StartDate = start,
                EndDate = end,
                IsActive = !hasActiveSprint && start.Date <= today && today <= end.Date
            };
            dbContext.Sprints.Add(sprint);
            sprintsByName[name] = sprint.Id;
        }
    }

    private static string LastPartOf(string iterationPath) =>
        (iterationPath.Split('\\', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? iterationPath).Trim();

    /// <summary>
    /// Matches the last part of the iteration path to a sprint name. Items without a match stay outside a sprint.
    /// </summary>
    private static void ResolveSprint(
        WorkItem workItem,
        ImportedWorkItem importedItem,
        IReadOnlyDictionary<string, Guid> sprintsByName)
    {
        if (string.IsNullOrWhiteSpace(importedItem.IterationPath))
        {
            return;
        }

        if (sprintsByName.TryGetValue(LastPartOf(importedItem.IterationPath), out var sprintId))
        {
            workItem.SprintId = sprintId;
        }
    }
}
