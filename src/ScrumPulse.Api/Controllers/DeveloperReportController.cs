namespace ScrumPulse.Api.Controllers;

using Microsoft.AspNetCore.Mvc;
using ScrumPulse.Api.Filters;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Services;

/// <summary>Figures about individuals, so only for a Scrum Master.</summary>
[Route("api/developer-report")]
[RequireScrumMaster]
public class DeveloperReportController(IDeveloperReportService reports) : BaseApiController
{
    [HttpGet]
    [ProducesResponseType(typeof(DeveloperReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DeveloperReportDto>> Get(
        [FromQuery] Guid? fromSprintId = null,
        [FromQuery] Guid? toSprintId = null,
        CancellationToken cancellationToken = default) =>
        await reports.CreateAsync(fromSprintId, toSprintId, cancellationToken) is { } report
            ? Ok(report)
            : NotFound(new { message = "No sprint has started in this period." });
}
