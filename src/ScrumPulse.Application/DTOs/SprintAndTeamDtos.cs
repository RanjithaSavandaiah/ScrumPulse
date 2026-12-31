namespace ScrumPulse.Application.DTOs;

using System.ComponentModel.DataAnnotations;
using ScrumPulse.Domain.Enums;

public record CreateSprintRequest(
    [Required][StringLength(100, MinimumLength = 3)] string Name,
    [StringLength(500)] string Goal = "",
    [Required] DateTime StartDate = default,
    [Required] DateTime EndDate = default,
    bool IsActive = true,
    [Range(0, 500)] int CommittedStoryPoints = 0,
    [Range(1, 10)] int ConfidenceScore = 8,
    [StringLength(500)] string? ConfidenceNotes = null,
    [Range(1.0, 24.0)] double DailyWorkingHours = 8.5
);

public record UpdateSprintRequest(
    [Required][StringLength(100, MinimumLength = 3)] string Name,
    [StringLength(500)] string Goal = "",
    [Required] DateTime StartDate = default,
    [Required] DateTime EndDate = default,
    [Range(0, 500)] int CommittedStoryPoints = 0,
    [Range(0, 500)] int DeliveredStoryPoints = 0,
    [Range(1, 10)] int ConfidenceScore = 8,
    [StringLength(500)] string? ConfidenceNotes = null,
    [Range(1.0, 24.0)] double DailyWorkingHours = 8.5
);

public record CreateTeamMemberRequest(
    [Required][StringLength(100, MinimumLength = 2)] string Name,
    [Required][EmailAddress][StringLength(200)] string Email,
    RoleType Role = RoleType.Developer,
    [StringLength(50)] string Location = "Offshore",
    [StringLength(50)] string TimeZone = "Asia/Kolkata",
    [StringLength(5)] string? Avatar = null,
    [Range(1, 10)] int ActiveWipLimit = 3,
    Guid? TeamId = null
);

public record UpdateTeamMemberRequest(
    [Required][StringLength(100, MinimumLength = 2)] string Name,
    [Required][EmailAddress][StringLength(200)] string Email,
    RoleType Role,
    [StringLength(50)] string Location = "Offshore",
    [StringLength(50)] string TimeZone = "Asia/Kolkata",
    [StringLength(5)] string? Avatar = null,
    [Range(1, 10)] int ActiveWipLimit = 3,
    Guid? TeamId = null
);

public record AssignMemberSquadRequest(Guid? TeamId);

public record SprintDto(
    Guid Id,
    string Name,
    string Goal,
    DateTime StartDate,
    DateTime EndDate,
    bool IsActive,
    int CommittedStoryPoints,
    int DeliveredStoryPoints,
    int ConfidenceScore,
    string? ConfidenceNotes,
    double DailyWorkingHours,
    Guid? TeamId
);
