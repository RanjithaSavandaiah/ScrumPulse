namespace ScrumPulse.Api.Middleware;

using Microsoft.AspNetCore.OutputCaching;
using ScrumPulse.Api.Security;
using ScrumPulse.Application.Common.Security;

/// <summary>Drops a squad's cached responses once that squad saves a change, so the next read shows it.</summary>
public sealed class SquadCacheInvalidationMiddleware(RequestDelegate next, IOutputCacheStore cache)
{
    public Task InvokeAsync(HttpContext context)
    {
        var isRead = HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method);

        if (!isRead && context.User.GetTeamSession() is { } session)
        {
            // Before the response is sent, because the caller may read again right away.
            context.Response.OnStarting(async () =>
            {
                if (context.Response.StatusCode < StatusCodes.Status400BadRequest)
                {
                    await cache.EvictByTagAsync(TenantOutputCachePolicy.TagFor(session.TeamId), CancellationToken.None);
                }
            });
        }

        return next(context);
    }
}
