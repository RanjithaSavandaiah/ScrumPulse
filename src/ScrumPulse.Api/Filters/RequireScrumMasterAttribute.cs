namespace ScrumPulse.Api.Filters;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using ScrumPulse.Application.Common.Security;

/// <summary>Allows Scrum Master, CDL and Agile Coach. The role comes from the signed session.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public sealed class RequireScrumMasterAttribute : Attribute, IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var session = context.HttpContext.User.GetTeamSession();

        if (session is null)
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "No active squad session",
                Detail = "Join a squad with its join code to continue."
            })
            {
                StatusCode = StatusCodes.Status401Unauthorized
            };
            return;
        }

        if (!session.Value.IsPrivileged)
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Scrum Master access required",
                Detail = "Switch to the Scrum Master role and enter the squad PIN to perform this action."
            })
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
        }
    }
}
