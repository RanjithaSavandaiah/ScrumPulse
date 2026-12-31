namespace ScrumPulse.Application.DTOs;

using System.ComponentModel.DataAnnotations;
using ScrumPulse.Domain.Enums;

// The token is never returned, not even masked.
public sealed record BoardConnectionDto(
    Guid Id,
    WorkItemOrigin Provider,
    string OrganizationUrl,
    string ProjectName,
    string? TeamOrAreaPath,
    bool HasStoredCredential,
    BoardAssigneeFilter AssigneeFilter,
    ContentSensitivityPolicy ContentPolicy,
    bool IsEnabled,
    DateTime? LastSyncedAtUtc,
    string? LastSyncStatus,
    int LastSyncItemCount,
    IReadOnlyDictionary<string, WorkItemStatus> StateMapping);

/// <param name="PersonalAccessToken">Null keeps the stored token.</param>
/// <param name="StateMapping">Empty means the Azure DevOps defaults.</param>
public sealed record SaveBoardConnectionRequest(
    [Required]
    [Url]
    [StringLength(300, MinimumLength = 8)]
    string OrganizationUrl,

    [Required]
    [StringLength(200, MinimumLength = 1)]
    string ProjectName,

    [StringLength(400)]
    string? TeamOrAreaPath,

    [StringLength(500, MinimumLength = 8)]
    string? PersonalAccessToken,

    BoardAssigneeFilter AssigneeFilter = BoardAssigneeFilter.RosterMembersOnly,

    ContentSensitivityPolicy ContentPolicy = ContentSensitivityPolicy.MetricsOnly,

    bool IsEnabled = true,

    IReadOnlyDictionary<string, WorkItemStatus>? StateMapping = null);

/// <param name="UnmappedStates">Columns without a stage. Reported, because a guess would distort the metrics.</param>
public sealed record BoardSyncResultDto(
    int ImportedCount,
    int CreatedCount,
    IReadOnlyList<string> UnmappedStates,
    IReadOnlyList<string> UnmatchedAssignees,
    IReadOnlyList<string> Warnings,
    DateTime SyncedAtUtc);

// Message never contains the response of the board.
public sealed record BoardConnectionTestResult(bool Succeeded, string? Message);

public sealed record BoardStateMappingDefaultsDto(
    IReadOnlyDictionary<string, WorkItemStatus> AzureDevOpsDefaults);
