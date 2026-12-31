namespace ScrumPulse.Api.Controllers;

using Microsoft.AspNetCore.Mvc;
using ScrumPulse.Api.Filters;
using ScrumPulse.Application.CQRS;
using ScrumPulse.Application.CQRS.Holidays;
using ScrumPulse.Application.DTOs;

/// <summary>Public holidays of the squad. Everybody sees them, and a lead enters them.</summary>
public class HolidaysController(IMediator mediator) : BaseApiController
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<PublicHolidayDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PublicHolidayDto>>> GetAll(CancellationToken cancellationToken = default) =>
        Ok(await mediator.QueryAsync(new GetHolidaysQuery(), cancellationToken));

    [RequireScrumMaster]
    [HttpPost]
    [ProducesResponseType(typeof(IReadOnlyList<PublicHolidayDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<PublicHolidayDto>>> Add([FromBody] AddHolidaysRequest request, CancellationToken cancellationToken = default) =>
        Answer(await mediator.SendAsync(new AddHolidaysCommand(request), cancellationToken));

    [RequireScrumMaster]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken = default) =>
        await mediator.SendAsync(new DeleteHolidayCommand(id), cancellationToken) ? NoContent() : NotFound();
}
