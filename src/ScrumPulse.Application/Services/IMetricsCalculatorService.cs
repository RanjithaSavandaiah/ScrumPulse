namespace ScrumPulse.Application.Services;
using ScrumPulse.Application.DTOs;

public interface IMetricsCalculatorService
{
    Task<SprintCapacityDto> CalculateSprintCapacityAsync(Guid sprintId, CancellationToken cancellationToken = default);
    Task<ExecutiveReportDto> GenerateExecutiveReportAsync(Guid sprintId, CancellationToken cancellationToken = default);
    Task<SprintVelocityTrendDto> GetVelocityTrendAsync(int count = 6, CancellationToken cancellationToken = default);
    Task<SprintHealthDto> CalculateSprintHealthAsync(Guid sprintId, CancellationToken cancellationToken = default);
    Task<SprintComparisonDto> CompareSprintsAsync(Guid sprintAId, Guid sprintBId, CancellationToken cancellationToken = default);
}
