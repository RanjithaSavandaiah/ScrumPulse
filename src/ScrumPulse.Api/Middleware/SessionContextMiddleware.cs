namespace ScrumPulse.Api.Middleware;

using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.Common.Security;

/// <summary>
/// Passes team and name from the session to the data layer. Do not read them from headers, anybody can set
/// those.
/// </summary>
public sealed class SessionContextMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ITenantContext tenantContext)
    {
        var session = context.User.GetTeamSession();

        if (session is { } activeSession)
        {
            tenantContext.CurrentTeamId = activeSession.TeamId;
            tenantContext.CurrentUser = activeSession.DisplayName;
        }
        else
        {
            // Without a squad the filter matches nothing.
            tenantContext.CurrentTeamId = null;
            tenantContext.CurrentUser = null;
        }

        await next(context);
    }
}
