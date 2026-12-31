namespace ScrumPulse.Api.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ScrumPulse.Infrastructure.Demo;

/// <param name="Id">Send it in the X-Demo header with every request.</param>
/// <param name="Pin">For the Scrum Master role.</param>
/// <param name="PersonalCode">Signs in as the member whose reviews the demo shows.</param>
public record DemoStartedResponse(string Id, string Pin, string PersonalCode);

/// <summary>Sample squads to try everything with. Each visitor has their own copy, which is deleted afterwards.</summary>
[Route("api/demo")]
public sealed class DemoController(DemoSandboxes sandboxes, DemoContext demoContext) : BaseApiController
{
    [AllowAnonymous]
    [HttpPost]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(DemoStartedResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<DemoStartedResponse>> Start(CancellationToken cancellationToken = default)
    {
        var sandbox = await sandboxes.CreateAsync(cancellationToken);
        return Ok(new DemoStartedResponse(sandbox.Id, DemoSandbox.Pin, DemoData.PersonalCode));
    }

    /// <summary>Deletes the demo of the caller.</summary>
    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult End()
    {
        if (demoContext.Sandbox is { } sandbox) sandboxes.Remove(sandbox.Id);
        return NoContent();
    }
}
