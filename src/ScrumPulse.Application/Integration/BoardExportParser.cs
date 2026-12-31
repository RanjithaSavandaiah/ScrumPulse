namespace ScrumPulse.Application.Integration;

using System.Globalization;
using System.Text;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Enums;

/// <param name="Warnings">Rows that were skipped, and why.</param>
public sealed record BoardExportParseResult(
    IReadOnlyList<ImportedWorkItem> Items,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string>? UnmappedStates = null);

/// <summary>Reads the CSV export of an Azure DevOps query. It has no history, so the stage dates stay empty.</summary>
public static class BoardExportParser
{
    /// <summary>The file is held in memory, and the free container does not have much.</summary>
    public const int MaximumRowCount = 5_000;

    /// <summary>Header names per field, by preference. They depend on the query, and Excel adds spaces.</summary>
    private static readonly string[] IdHeaders = ["id", "work item id", "workitemid", "workitem id"];
    private static readonly string[] TitleHeaders = ["title", "work item title", "name"];
    private static readonly string[] TypeHeaders = ["work item type", "type", "workitemtype"];
    private static readonly string[] StateHeaders = ["state", "status", "board column", "column"];
    private static readonly string[] AssignedToHeaders = ["assigned to", "assignedto", "assignee"];
    private static readonly string[] IterationHeaders = ["iteration path", "iteration", "sprint"];
    private static readonly string[] StoryPointHeaders = ["story points", "storypoints", "effort", "size"];
    private static readonly string[] EstimateHeaders = ["original estimate", "originalestimate", "estimated hours"];
    private static readonly string[] ParentHeaders = ["parent", "parent id"];
    private static readonly string[] PriorityHeaders = ["priority"];
    private static readonly string[] CreatedDateHeaders = ["created date", "createddate", "created"];
    private static readonly string[] ClosedDateHeaders = ["closed date", "closeddate", "resolved date"];
    private static readonly string[] ActivatedDateHeaders = ["activated date", "activateddate", "start date"];

    public static BoardExportParseResult Parse(
        string csvContent,
        BoardStateMapping mapping,
        ContentSensitivityPolicy contentPolicy)
    {
        ArgumentNullException.ThrowIfNull(mapping);

        if (string.IsNullOrWhiteSpace(csvContent))
        {
            return new BoardExportParseResult([], ["The file was empty."]);
        }

        var rows = ReadCsvRows(csvContent);

        if (rows.Count <= 1)
        {
            return new BoardExportParseResult([], ["The file contained no rows."]);
        }

        var headerPositions = MapHeaderPositions(rows[0]);
        var idColumn = FindColumn(headerPositions, IdHeaders);

        if (idColumn is null)
        {
            return new BoardExportParseResult(
                [],
                [
                    "No work item ID column was found. Re-export the query with the ID column " +
                    "included, which is what lets a repeated import update the same items " +
                    "instead of duplicating them."
                ]);
        }

        var titleColumn = FindColumn(headerPositions, TitleHeaders);
        var typeColumn = FindColumn(headerPositions, TypeHeaders);
        var stateColumn = FindColumn(headerPositions, StateHeaders);
        var assignedToColumn = FindColumn(headerPositions, AssignedToHeaders);
        var iterationColumn = FindColumn(headerPositions, IterationHeaders);
        var storyPointsColumn = FindColumn(headerPositions, StoryPointHeaders);
        var estimateColumn = FindColumn(headerPositions, EstimateHeaders);
        var parentColumn = FindColumn(headerPositions, ParentHeaders);
        var priorityColumn = FindColumn(headerPositions, PriorityHeaders);
        var createdColumn = FindColumn(headerPositions, CreatedDateHeaders);
        var closedColumn = FindColumn(headerPositions, ClosedDateHeaders);
        var activatedColumn = FindColumn(headerPositions, ActivatedDateHeaders);

        List<ImportedWorkItem> items = [with(capacity: rows.Count - 1)];
        List<string> warnings = [];
        List<string> observedStates = [];
        HashSet<string> seenExternalIds = [with(StringComparer.OrdinalIgnoreCase)];

        if (stateColumn is null)
        {
            warnings.Add(
                "No State column was found, so every item was imported as Backlog. Re-export " +
                "with State included to get stage figures.");
        }

        for (var rowIndex = 1; rowIndex < rows.Count; rowIndex++)
        {
            if (items.Count >= MaximumRowCount)
            {
                warnings.Add(
                    $"The file held more than {MaximumRowCount:N0} rows; the rest were ignored. " +
                    "Narrow the query and import again.");
                break;
            }

            var row = rows[rowIndex];
            var externalId = ReadCell(row, idColumn.Value);

            if (string.IsNullOrWhiteSpace(externalId))
            {
                // Excel adds an empty last line.
                if (row.Any(cell => !string.IsNullOrWhiteSpace(cell)))
                {
                    warnings.Add($"Row {rowIndex + 1} had no work item ID and was skipped.");
                }

                continue;
            }

            // Queries with a hierarchy repeat the parent for each child.
            if (!seenExternalIds.Add(externalId))
            {
                continue;
            }

            var boardState = stateColumn is null ? null : ReadCell(row, stateColumn.Value);

            if (!string.IsNullOrWhiteSpace(boardState))
            {
                observedStates.Add(boardState);
            }

            var status = mapping.Resolve(boardState) ?? WorkItemStatus.Backlog;
            var title = titleColumn is null ? null : ReadCell(row, titleColumn.Value);
            var parentId = parentColumn is null ? null : ReadCell(row, parentColumn.Value);
            var parentKey = string.IsNullOrWhiteSpace(parentId) ? null : $"AB#{parentId}";

            items.Add(new ImportedWorkItem
            {
                ExternalId = externalId,
                Key = $"AB#{externalId}",

                Title = contentPolicy == ContentSensitivityPolicy.MetricsOnly
                    ? $"AB#{externalId}"
                    : SensitiveContentRedactor.Redact(title) ?? $"AB#{externalId}",

                // Never imported, descriptions contain customer data.
                Description = string.Empty,

                // The address contains the name of the client.
                ExternalUrl = null,

                Type = MapWorkItemType(typeColumn is null ? null : ReadCell(row, typeColumn.Value)),
                Status = status,
                Priority = MapPriority(priorityColumn is null ? null : ReadCell(row, priorityColumn.Value)),
                StoryPoints = ParseStoryPoints(storyPointsColumn is null ? null : ReadCell(row, storyPointsColumn.Value)),
                AssignedToDisplayName = NormaliseIdentity(
                    assignedToColumn is null ? null : ReadCell(row, assignedToColumn.Value)),
                IterationPath = iterationColumn is null ? null : ReadCell(row, iterationColumn.Value),
                CreatedAtUtc = ParseDate(createdColumn is null ? null : ReadCell(row, createdColumn.Value))
                    ?? DateTime.UtcNow,
                BoardState = boardState,
                EstimatedHours = ParseHours(estimateColumn is null ? null : ReadCell(row, estimateColumn.Value)),
                ParentKey = parentKey,
                TitleFingerprint = string.IsNullOrWhiteSpace(title) ? null : TitleFingerprint.Of(parentKey, title),

                // An export has only these two dates.
                Timeline = new StageTimeline
                {
                    PickedUpAtUtc = ParseDate(activatedColumn is null ? null : ReadCell(row, activatedColumn.Value)),
                    CompletedAtUtc = ParseDate(closedColumn is null ? null : ReadCell(row, closedColumn.Value))
                }
            });
        }

        var unmappedStates = mapping.FindUnmappedStates(observedStates);

        if (unmappedStates.Count > 0)
        {
            warnings.Add(
                "These board states had no mapping and were imported as Backlog: " +
                string.Join(", ", unmappedStates) +
                ". Map them on the connection settings page and import again.");
        }

        if (items.Count > 0)
        {
            warnings.Add(
                "A CSV export carries no history, so stage timestamps could not be derived. " +
                "Cycle-time figures for these items will read as not measured until the board " +
                "is connected with a token.");
        }

        return new BoardExportParseResult(items, warnings, [.. unmappedStates]);
    }

    /// <summary>
    /// Splits CSV into cells. Titles contain commas and descriptions line breaks, so a simple split does not work.
    /// </summary>
    private static List<string[]> ReadCsvRows(string content)
    {
        var rows = new List<string[]>();
        List<string> currentRow = [];
        var currentCell = new StringBuilder();
        var isInsideQuotes = false;

        // Excel adds a BOM, which would become part of the first header.
        var text = content.TrimStart('﻿');

        for (var position = 0; position < text.Length; position++)
        {
            var character = text[position];

            if (isInsideQuotes)
            {
                if (character != '"')
                {
                    currentCell.Append(character);
                    continue;
                }

                // Two quotes inside a field are one quote.
                if (position + 1 < text.Length && text[position + 1] == '"')
                {
                    currentCell.Append('"');
                    position++;
                    continue;
                }

                isInsideQuotes = false;
                continue;
            }

            switch (character)
            {
                case '"':
                    isInsideQuotes = true;
                    break;

                case ',':
                    currentRow.Add(currentCell.ToString().Trim());
                    currentCell.Clear();
                    break;

                case '\r':
                    break;

                case '\n':
                    currentRow.Add(currentCell.ToString().Trim());
                    currentCell.Clear();
                    rows.Add([.. currentRow]);
                    currentRow.Clear();
                    break;

                default:
                    currentCell.Append(character);
                    break;
            }
        }

        if (currentCell.Length > 0 || currentRow.Count > 0)
        {
            currentRow.Add(currentCell.ToString().Trim());
            rows.Add([.. currentRow]);
        }

        return rows;
    }

    private static Dictionary<string, int> MapHeaderPositions(string[] headerRow)
    {
        var positions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        for (var column = 0; column < headerRow.Length; column++)
        {
            var header = headerRow[column].Trim();

            if (header.Length == 0)
            {
                continue;
            }

            // The first column wins when a name occurs twice.
            positions.TryAdd(header, column);
        }

        return positions;
    }

    private static int? FindColumn(Dictionary<string, int> headerPositions, string[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (headerPositions.TryGetValue(candidate, out var exactPosition))
            {
                return exactPosition;
            }
        }

        // Some templates export full names such as "Microsoft.VSTS.Scheduling.StoryPoints". The leftmost column wins.
        foreach (var candidate in candidates)
        {
            var match = headerPositions
                .Where(entry => entry.Key.Replace(".", " ").Contains(candidate, StringComparison.OrdinalIgnoreCase))
                .OrderBy(entry => entry.Value)
                .Select(entry => (int?)entry.Value)
                .FirstOrDefault();

            if (match is not null)
            {
                return match;
            }
        }

        return null;
    }

    private static string ReadCell(string[] row, int column) =>
        column >= 0 && column < row.Length ? row[column].Trim() : string.Empty;

    /// <summary>"Display Name &lt;email@domain&gt;" becomes the name.</summary>
    private static string? NormaliseIdentity(string? exportedIdentity)
    {
        if (string.IsNullOrWhiteSpace(exportedIdentity))
        {
            return null;
        }

        var emailStart = exportedIdentity.IndexOf('<', StringComparison.Ordinal);
        var displayName = emailStart > 0 ? exportedIdentity[..emailStart] : exportedIdentity;

        return displayName.Trim().Length == 0 ? null : displayName.Trim();
    }

    private static WorkItemType MapWorkItemType(string? exportedType) =>
        exportedType?.Trim().ToLowerInvariant() switch
        {
            "bug" or "defect" or "issue" => WorkItemType.Bug,
            "task" => WorkItemType.TaskPbi,
            "epic" or "feature" => WorkItemType.UserStory,
            "user story" or "product backlog item" or "requirement" or "story" => WorkItemType.UserStory,
            _ => WorkItemType.UserStory
        };

    /// <summary>In Azure DevOps 1 is the most urgent.</summary>
    private static PriorityLevel MapPriority(string? exportedPriority) =>
        int.TryParse(exportedPriority, NumberStyles.Integer, CultureInfo.InvariantCulture, out var priority)
            ? priority switch
            {
                1 => PriorityLevel.Critical,
                2 => PriorityLevel.High,
                3 => PriorityLevel.Medium,
                _ => PriorityLevel.Low
            }
            : PriorityLevel.Medium;

    /// <summary>Points are exported as decimals. Empty is zero, not a default estimate.</summary>
    private static int ParseStoryPoints(string? exportedPoints) =>
        double.TryParse(exportedPoints, NumberStyles.Float, CultureInfo.InvariantCulture, out var points)
            ? (int)Math.Round(Math.Clamp(points, 0, 1_000))
            : 0;

    private static double? ParseHours(string? exportedHours) =>
        double.TryParse(exportedHours, NumberStyles.Float, CultureInfo.InvariantCulture, out var hours) ? hours : null;

    /// <summary>Tries the invariant culture first, then the one of the server.</summary>
    private static DateTime? ParseDate(string? exportedDate)
    {
        if (string.IsNullOrWhiteSpace(exportedDate))
        {
            return null;
        }

        const DateTimeStyles styles = DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal;

        if (DateTime.TryParse(exportedDate, CultureInfo.InvariantCulture, styles, out var invariantDate))
        {
            return invariantDate;
        }

        return DateTime.TryParse(exportedDate, CultureInfo.CurrentCulture, styles, out var localeDate)
            ? localeDate
            : null;
    }
}
