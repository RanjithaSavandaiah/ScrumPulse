namespace ScrumPulse.Application.Integration;

using System.Text.Json;
using ScrumPulse.Domain.Enums;

/// <summary>
/// Maps the states of a board to stages. "Code Review" can mean different things on two boards, so the Scrum
/// Master decides. Unknown states are reported.
/// </summary>
public sealed class BoardStateMapping
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly Dictionary<string, WorkItemStatus> _stageByBoardState;

    private BoardStateMapping(IReadOnlyDictionary<string, WorkItemStatus> stageByBoardState) =>
        _stageByBoardState = new(stageByBoardState, StringComparer.OrdinalIgnoreCase);

    /// <summary>The states of the Agile, Scrum and CMMI templates.</summary>
    public static IReadOnlyDictionary<string, WorkItemStatus> AzureDevOpsDefaults { get; } =
        new Dictionary<string, WorkItemStatus>(StringComparer.OrdinalIgnoreCase)
        {
            ["New"] = WorkItemStatus.Backlog,
            ["Proposed"] = WorkItemStatus.Backlog,
            ["To Do"] = WorkItemStatus.Backlog,
            ["Approved"] = WorkItemStatus.Backlog,
            ["Open"] = WorkItemStatus.Backlog,

            ["Active"] = WorkItemStatus.InProgress,
            ["Doing"] = WorkItemStatus.InProgress,
            ["In Progress"] = WorkItemStatus.InProgress,
            ["Committed"] = WorkItemStatus.InProgress,

            ["Code Review"] = WorkItemStatus.PrCreated,
            ["In Review"] = WorkItemStatus.PrCreated,
            ["Review"] = WorkItemStatus.PrCreated,

            ["Ready to Merge"] = WorkItemStatus.PrApproved,
            ["Approved for Merge"] = WorkItemStatus.PrApproved,

            ["Merged"] = WorkItemStatus.Merged,
            ["Ready for Test"] = WorkItemStatus.Merged,

            ["Testing"] = WorkItemStatus.InQa,
            ["In QA"] = WorkItemStatus.InQa,
            ["QA"] = WorkItemStatus.InQa,
            ["Resolved"] = WorkItemStatus.InQa,

            ["Done"] = WorkItemStatus.Done,
            ["Closed"] = WorkItemStatus.Done,
            ["Completed"] = WorkItemStatus.Done
        };

    public static BoardStateMapping FromJson(string? mappingJson)
    {
        if (string.IsNullOrWhiteSpace(mappingJson))
        {
            return new BoardStateMapping(AzureDevOpsDefaults);
        }

        try
        {
            var stored = JsonSerializer.Deserialize<Dictionary<string, WorkItemStatus>>(
                mappingJson,
                SerializerOptions);

            return new BoardStateMapping(stored is { Count: > 0 } ? stored : AzureDevOpsDefaults);
        }
        catch (JsonException)
        {
            // The sync still works with the defaults, and the unmapped states show that something is wrong.
            return new BoardStateMapping(AzureDevOpsDefaults);
        }
    }

    public static string ToJson(IReadOnlyDictionary<string, WorkItemStatus> mapping) =>
        JsonSerializer.Serialize(mapping, SerializerOptions);

    /// <summary>Null when the state has not been mapped.</summary>
    public WorkItemStatus? Resolve(string? boardState) =>
        !string.IsNullOrWhiteSpace(boardState) && _stageByBoardState.TryGetValue(boardState, out var stage)
            ? stage
            : null;

    public IReadOnlyDictionary<string, WorkItemStatus> ToDictionary() =>
        new Dictionary<string, WorkItemStatus>(_stageByBoardState, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<string> FindUnmappedStates(IEnumerable<string> observedStates) =>
        [.. observedStates
            .Where(state => !string.IsNullOrWhiteSpace(state) && !_stageByBoardState.ContainsKey(state))
            .Distinct(StringComparer.OrdinalIgnoreCase)];
}
