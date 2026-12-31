namespace ScrumPulse.Application.DTOs;

using System.ComponentModel.DataAnnotations;
using ScrumPulse.Domain.Enums;

public record TechDebtItemDto(
    Guid Id,
    string Title,
    string Description,
    TechDebtSeverity Severity,
    int EstimatedHours,
    TechDebtStatus Status,
    Guid? PayoffSprintId,
    Guid? AssigneeId,
    string? AssigneeName,
    DateTime CreatedAtUtc
);

public record CreateTechDebtRequest(
    [Required][StringLength(250, MinimumLength = 3)] string Title,
    [Required][StringLength(2000)] string Description,
    TechDebtSeverity Severity = TechDebtSeverity.Medium,
    [Range(1, 1000)] int EstimatedHours = 8,
    Guid? PayoffSprintId = null,
    Guid? AssigneeId = null,
    TechDebtStatus Status = TechDebtStatus.Identified
);

public record UpdateTechDebtRequest(
    [Required][StringLength(250, MinimumLength = 3)] string Title,
    [Required][StringLength(2000)] string Description,
    TechDebtSeverity Severity,
    [Range(1, 1000)] int EstimatedHours,
    TechDebtStatus Status,
    Guid? PayoffSprintId = null,
    Guid? AssigneeId = null
);

public record ResolveTechDebtRequest(TechDebtStatus Status = TechDebtStatus.Resolved);
