namespace ScrumPulse.Application.Services;

using ScrumPulse.Application.DTOs;

public interface IOverviewService
{
    Task<OverviewDto> GetAsync(CancellationToken cancellationToken = default);
}
