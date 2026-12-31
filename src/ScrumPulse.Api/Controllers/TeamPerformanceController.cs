namespace ScrumPulse.Api.Controllers;

using Microsoft.AspNetCore.Mvc;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Services;

/// <summary>Delivery figures, highlights and trends across the latest sprints.</summary>
[Route("api/[controller]")]
[Route("api/team-performance")]
public class TeamPerformanceController(ITeamPerformanceService performanceService) : BaseApiController
{
    [HttpGet("summary")]
    [ProducesResponseType(typeof(TeamPerformanceSummaryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TeamPerformanceSummaryDto>> GetSummary([FromQuery] int sprintCount = 6, CancellationToken cancellationToken = default) =>
        Ok(await performanceService.GetPerformanceSummaryAsync(sprintCount, cancellationToken));

    /// <summary>The highlights of the summary on their own, ready to show to a client.</summary>
    [HttpGet("highlights")]
    [ProducesResponseType(typeof(IReadOnlyList<TeamHighlightDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TeamHighlightDto>>> GetHighlights([FromQuery] int sprintCount = 6, CancellationToken cancellationToken = default) =>
        Ok(await performanceService.GetHighlightsAsync(sprintCount, cancellationToken));

    [HttpGet("growth-trend")]
    [ProducesResponseType(typeof(IReadOnlyList<SprintGrowthSnapshotDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SprintGrowthSnapshotDto>>> GetGrowthTrend([FromQuery] int sprintCount = 8, CancellationToken cancellationToken = default) =>
        Ok(await performanceService.GetGrowthTrendAsync(sprintCount, cancellationToken));
}
