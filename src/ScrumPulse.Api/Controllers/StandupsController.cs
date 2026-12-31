namespace ScrumPulse.Api.Controllers;

using Microsoft.AspNetCore.Mvc;
using ScrumPulse.Api.Filters;
using ScrumPulse.Api.Security;
using ScrumPulse.Application.CQRS;
using ScrumPulse.Application.CQRS.Standups;
using ScrumPulse.Application.DTOs;

public class StandupsController(IMediator mediator, ScrumMasterPin scrumMasterPin) : BaseApiController
{
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<DailyStandupDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<DailyStandupDto>>> GetAll(
        [FromQuery] Guid? sprintId = null,
        [FromQuery] Guid? memberId = null,
        [FromQuery] DateTime? date = null,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.QueryAsync(new GetStandupsQuery(sprintId, memberId, date), cancellationToken));

    [HttpPost]
    [ProducesResponseType(typeof(DailyStandupDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DailyStandupDto>> Submit([FromBody] SubmitStandupRequest request, CancellationToken cancellationToken)
    {
        return Answer(await mediator.SendAsync(new SubmitStandupCommand(request), cancellationToken));
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(DailyStandupDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DailyStandupDto>> Update(Guid id, [FromBody] SubmitStandupRequest request, CancellationToken cancellationToken)
    {
        return Answer(await mediator.SendAsync(new UpdateStandupCommand(id, request), cancellationToken));
    }

    [RequireScrumMaster]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await mediator.SendAsync(new DeleteStandupCommand(id), cancellationToken);
        return deleted ? NoContent() : NotFound();
    }

    /// <summary>Deletes all standups of the squad.</summary>
    [RequireScrumMaster]
    [HttpDelete("clear-all")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ClearAll(
        [FromHeader(Name = "X-Admin-Key")] string? adminKey,
        CancellationToken cancellationToken)
    {
        if (!scrumMasterPin.Matches(adminKey))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Admin key required for bulk deletion." });
        }

        await mediator.SendAsync(new ClearAllStandupsCommand(), cancellationToken);
        return NoContent();
    }
}
