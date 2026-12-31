namespace ScrumPulse.Application.Services;
using ScrumPulse.Application.DTOs;

public interface ITeamPerformanceService
{
    Task<TeamPerformanceSummaryDto> GetPerformanceSummaryAsync(int sprintCount = 6, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TeamHighlightDto>> GetHighlightsAsync(int sprintCount = 6, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SprintGrowthSnapshotDto>> GetGrowthTrendAsync(int sprintCount = 8, CancellationToken cancellationToken = default);
}
