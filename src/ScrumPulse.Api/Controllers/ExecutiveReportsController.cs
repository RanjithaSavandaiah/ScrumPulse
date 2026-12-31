namespace ScrumPulse.Api.Controllers;

using Microsoft.AspNetCore.Mvc;
using ScrumPulse.Application.Common.Security;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Services;

[Route("api/[controller]")]
[Route("api/executive-reports")]
public class ExecutiveReportsController(IMetricsCalculatorService metricsCalculatorService, IExportService exportService) : BaseApiController
{
    private const int DefaultVelocityTrendSprintCount = 6;
    [HttpGet("sprint/{sprintId:guid}")]
    public async Task<ActionResult<ExecutiveReportDto>> GetSprintReport(Guid sprintId, CancellationToken cancellationToken = default) =>
        Ok(await metricsCalculatorService.GenerateExecutiveReportAsync(sprintId, cancellationToken));

    [HttpGet("velocity-trend")]
    [ProducesResponseType(typeof(SprintVelocityTrendDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SprintVelocityTrendDto>> GetVelocityTrend([FromQuery] int count = DefaultVelocityTrendSprintCount, CancellationToken cancellationToken = default) =>
        Ok(await metricsCalculatorService.GetVelocityTrendAsync(count, cancellationToken));

    [HttpGet("sprint/{sprintId:guid}/health")]
    [ProducesResponseType(typeof(SprintHealthDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SprintHealthDto>> GetSprintHealth(Guid sprintId, CancellationToken cancellationToken = default) =>
        Ok(await metricsCalculatorService.CalculateSprintHealthAsync(sprintId, cancellationToken));

    [HttpGet("compare")]
    [ProducesResponseType(typeof(SprintComparisonDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SprintComparisonDto>> CompareSprints(
        [FromQuery] Guid sprintA,
        [FromQuery] Guid sprintB,
        CancellationToken cancellationToken = default)
    {
        // Throws KeyNotFoundException for an unknown sprint, which becomes 404.
        return Ok(await metricsCalculatorService.CompareSprintsAsync(sprintA, sprintB, cancellationToken));
    }

    [HttpGet("sprint/{sprintId:guid}/export-csv")]
    public async Task<IActionResult> ExportSprintCsv(Guid sprintId, CancellationToken cancellationToken = default)
    {
        var result = await exportService.ExportSprintCsvAsync(sprintId, cancellationToken);
        if (result == null) return NotFound();
        return File(result.Content, result.ContentType, result.FileName);
    }

    [HttpGet("export-json")]
    public async Task<IActionResult> ExportJson(CancellationToken cancellationToken = default)
    {
        var isPrivileged = User.GetTeamSession() is { IsPrivileged: true };
        var result = await exportService.ExportJsonAsync(includeOneToOneFeedback: isPrivileged, cancellationToken);
        return File(result.Content, result.ContentType, result.FileName);
    }
}
