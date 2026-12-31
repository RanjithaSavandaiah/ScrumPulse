namespace ScrumPulse.Application.Services;

using ScrumPulse.Application.DTOs;

public interface IDeveloperReportService
{
    /// <summary>Uses the last six sprints when none are given. Null when there are no sprints in that range.</summary>
    Task<DeveloperReportDto?> CreateAsync(Guid? fromSprintId, Guid? toSprintId, CancellationToken cancellationToken = default);
}
