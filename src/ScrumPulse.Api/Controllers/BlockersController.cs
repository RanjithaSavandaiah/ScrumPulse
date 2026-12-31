namespace ScrumPulse.Api.Controllers;

using Microsoft.AspNetCore.Mvc;
using ScrumPulse.Api.Filters;
using ScrumPulse.Application.CQRS;
using ScrumPulse.Application.CQRS.Blockers;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.Common.Security;
using ScrumPulse.Application.DTOs;

public class BlockersController(
    IMediator mediator,
    IIdempotencyStore idempotencyStore
) : BaseApiController
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<BlockerDto>>> GetAll([FromQuery] Guid? sprintId, CancellationToken cancellationToken = default) =>
        Ok(await mediator.QueryAsync(new GetBlockersQuery(sprintId), cancellationToken));

    [HttpPost]
    [ProducesResponseType(typeof(BlockerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BlockerDto>> Create(
        [FromBody] CreateBlockerRequest request,
        [FromHeader(Name = "X-Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            return BadRequest(new { message = "Blocker title is mandatory" });
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            return BadRequest(new { message = "Blocker context is mandatory" });
        }

        idempotencyKey = User.OwnRequestKey("Blocker", idempotencyKey);
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var cached = await idempotencyStore.GetResponseAsync<BlockerDto>(idempotencyKey, cancellationToken);
            if (cached != null) return Ok(cached);
        }

        var result = await mediator.SendAsync(new CreateBlockerCommand(request), cancellationToken);

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            // Also when the caller has gone: the blocker exists now, and a second attempt must not create another one.
            await idempotencyStore.SaveResponseAsync(idempotencyKey, result, cancellationToken: CancellationToken.None);
        }

        return Ok(result);
    }

    [HttpPost("{id:guid}/resolve")]
    [ProducesResponseType(typeof(BlockerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BlockerDto>> Resolve(Guid id, [FromBody] ResolveBlockerRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.ResolutionNotes))
        {
            return BadRequest(new { message = "Resolution notes are mandatory" });
        }

        var result = await mediator.SendAsync(new ResolveBlockerCommand(id, request), cancellationToken);
        if (result == null) return NotFound();
        return Ok(result);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BlockerDto>> Update(Guid id, [FromBody] CreateBlockerRequest request, CancellationToken cancellationToken = default)
    {
        var result = await mediator.SendAsync(new UpdateBlockerCommand(id, request), cancellationToken);
        if (result == null) return NotFound();
        return Ok(result);
    }

    [RequireScrumMaster]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken = default)
    {
        var success = await mediator.SendAsync(new DeleteBlockerCommand(id), cancellationToken);
        if (!success) return NotFound();
        return NoContent();
    }
}
