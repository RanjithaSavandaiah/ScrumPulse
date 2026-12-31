namespace ScrumPulse.Api.Controllers;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ScrumPulse.Domain.Common;

[ApiController]
[Route("api/[controller]")]
[EnableRateLimiting("global")]
public abstract class BaseApiController : ControllerBase
{
    protected ActionResult<T> Answer<T>(Result<T> result) where T : notnull => result switch
    {
        T value => Ok(value),
        Failure failure => Explain(failure)
    };

    /// <summary>The kind of failure decides the status.</summary>
    protected ActionResult Explain(Failure failure)
    {
        var body = new { message = failure.Message };

        return failure switch
        {
            Invalid => BadRequest(body),
            Missing => NotFound(body),
            AlreadyExists => Conflict(body)
        };
    }
}
