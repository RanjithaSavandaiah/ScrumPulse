namespace ScrumPulse.Api.Middleware;

using Microsoft.AspNetCore.Mvc;
using ScrumPulse.Infrastructure.Demo;

/// <summary>
/// Finds the demo a request belongs to. When it is over, the request ends here: it must never go on to the real data.
/// </summary>
public sealed class DemoMiddleware(RequestDelegate next, DemoSandboxes sandboxes)
{
    /// <summary>Holds the random id of the demo, which is all it takes to use it.</summary>
    public const string Header = "X-Demo";

    public async Task InvokeAsync(HttpContext httpContext, DemoContext demoContext)
    {
        if (httpContext.Request.Headers.TryGetValue(Header, out var id))
        {
            demoContext.Sandbox = sandboxes.Find(id.ToString());

            if (demoContext.Sandbox is null)
            {
                httpContext.Response.StatusCode = StatusCodes.Status410Gone;
                await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status410Gone,
                    Title = "The demo has ended",
                    Detail = "The demo was not used for a while, so its data is gone."
                });
                return;
            }
        }

        await next(httpContext);
    }
}
