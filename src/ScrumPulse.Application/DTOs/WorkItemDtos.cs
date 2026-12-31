namespace ScrumPulse.Application.DTOs;

using System.ComponentModel.DataAnnotations;
using ScrumPulse.Application.Common.Validation;
using ScrumPulse.Domain.Enums;

public record WorkItemDto(
    Guid Id,
    string Key,
    string Title,
    string Description,
    WorkItemType Type,
    WorkItemStatus Status,
    PriorityLevel Priority,
    int StoryPoints,
    Guid? AssigneeId,
    string? AssigneeName,
    Guid? SprintId,
    string? PrNumber,
    string? PrUrl,
    string? PrBranch,
    string? TargetBranch,
    Guid? PrReviewerId,
    string? PrReviewerName,
    DateTime CreatedAtUtc,
    DateTime? PickedUpAtUtc,
    DateTime? PrCreatedAtUtc,
    DateTime? PrApprovedAtUtc,
    DateTime? PrMergedAtUtc,
    DateTime? QaStartedAtUtc,
    DateTime? CompletedAtUtc,
    bool DorAcceptanceCriteriaDefined,
    bool DorDependenciesIdentified,
    bool DorWireframeAvailable,
    bool DodUnitTestsPassed,
    bool DodPeerReviewCompleted,
    bool DodMergedToMaster,
    bool DodStagingVerified,
    bool IsEscapedDefect,
    string? DefectRootCause,
    double? PickupLatencyHours,
    double? DevCycleTimeHours,
    double? PrReviewLatencyHours,
    double? PrMergeLatencyHours,
    double? QaTestingLatencyHours,
    double? TotalCycleTimeHours,
    double? EstimatedHours = null,
    double DaysInCurrentStatus = 0,
    Dictionary<string, bool>? QualityGateResults = null,
    string? ParentKey = null,
    string? BoardState = null,
    string? ExternalUrl = null
);

public record CreateWorkItemRequest(
    [Required][StringLength(250, MinimumLength = 3)] string Title,
    [StringLength(4000)] string Description = "",
    WorkItemType Type = WorkItemType.UserStory,
    PriorityLevel Priority = PriorityLevel.Medium,
    [Range(0, 100)] int StoryPoints = 0,
    Guid? AssigneeId = null,
    Guid? SprintId = null,
    [StringLength(50)] string? PrNumber = null,
    [StringLength(500)][WebLink] string? PrUrl = null,
    [StringLength(100)] string? PrBranch = null,
    [StringLength(100)] string? TargetBranch = null,
    [Range(0, 1000)] double? EstimatedHours = null,
    [StringLength(64)] string? ParentKey = null
);

public record UpdateWorkItemRequest(
    [Required][StringLength(250, MinimumLength = 3)] string Title,
    [StringLength(4000)] string Description = "",
    WorkItemType Type = WorkItemType.UserStory,
    PriorityLevel Priority = PriorityLevel.Medium,
    [Range(0, 100)] int StoryPoints = 0,
    Guid? AssigneeId = null,
    Guid? SprintId = null,
    [StringLength(50)] string? PrNumber = null,
    [StringLength(500)][WebLink] string? PrUrl = null,
    [StringLength(100)] string? PrBranch = null,
    [StringLength(100)] string? TargetBranch = null,
    [Range(0, 1000)] double? EstimatedHours = null,
    [StringLength(64)] string? ParentKey = null
);

public record AdvanceStageRequest(
    WorkItemStatus TargetStatus,
    DateTime? CustomTimestampUtc = null,
    [StringLength(50)] string? PrNumber = null,
    [StringLength(500)][WebLink] string? PrUrl = null,
    Guid? ReviewerId = null
);

public record UpdateQualityGatesRequest(
    bool DorAcceptanceCriteria,
    bool DorDependencies,
    bool DorWireframe,
    bool DodUnitTests,
    bool DodPeerReview,
    bool DodMergedToMaster,
    bool DodStagingVerified,
    Dictionary<string, bool>? CustomCriteriaChecks = null
);
