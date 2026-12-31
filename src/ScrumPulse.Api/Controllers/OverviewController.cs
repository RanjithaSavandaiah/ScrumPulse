namespace ScrumPulse.Api.Controllers;

using Microsoft.AspNetCore.Mvc;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Services;

[Route("api/overview")]
public class OverviewController(IOverviewService overview) : BaseApiController
{
    [HttpGet]
    [ProducesResponseType(typeof(OverviewDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<OverviewDto>> Get(CancellationToken cancellationToken = default) => Ok(await overview.GetAsync(cancellationToken));
}
