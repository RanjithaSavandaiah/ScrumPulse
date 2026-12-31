namespace ScrumPulse.Tests.Filters;

using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using ScrumPulse.Api.Filters;
using ScrumPulse.Application.Common.Security;
using ScrumPulse.Domain.Enums;
using Xunit;

public class RequireScrumMasterAttributeTests
{
    private static AuthorizationFilterContext CreateFilterContext(RoleType? role)
    {
        var httpContext = new DefaultHttpContext();

        if (role is { } grantedRole)
        {
            httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ScrumPulseClaimTypes.TeamId, Guid.NewGuid().ToString()),
                    new Claim(ScrumPulseClaimTypes.TeamRole, grantedRole.ToString()),
                    new Claim(ScrumPulseClaimTypes.DisplayName, "Test Member")
                ],
                authenticationType: "TestSession"));
        }

        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        return new AuthorizationFilterContext(actionContext, []);
    }

    [Theory]
    [InlineData(RoleType.ScrumMaster)]
    [InlineData(RoleType.Cdl)]
    [InlineData(RoleType.AgileCoach)]
    public void OnAuthorization_AllowsPrivilegedRoles(RoleType role)
    {
        var filter = new RequireScrumMasterAttribute();
        var context = CreateFilterContext(role);

        filter.OnAuthorization(context);

        Assert.Null(context.Result);
    }

    [Theory]
    [InlineData(RoleType.Developer)]
    [InlineData(RoleType.QaEngineer)]
    [InlineData(RoleType.ProductOwner)]
    [InlineData(RoleType.ClientStakeholder)]
    public void OnAuthorization_ForbidsUnprivilegedRoles(RoleType role)
    {
        var filter = new RequireScrumMasterAttribute();
        var context = CreateFilterContext(role);

        filter.OnAuthorization(context);

        var result = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(StatusCodes.Status403Forbidden, result.StatusCode);
    }

    [Fact]
    public void OnAuthorization_RejectsAnonymousCaller()
    {
        var filter = new RequireScrumMasterAttribute();
        var context = CreateFilterContext(role: null);

        filter.OnAuthorization(context);

        var result = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(StatusCodes.Status401Unauthorized, result.StatusCode);
    }

    [Fact]
    public void OnAuthorization_IgnoresSpoofedRoleHeader()
    {
        // Authorisation reads the signed session, not the request. Setting a role
        // header by hand gains the caller nothing.
        var filter = new RequireScrumMasterAttribute();
        var context = CreateFilterContext(RoleType.Developer);
        context.HttpContext.Request.Headers["X-User-Role"] = "ScrumMaster";

        filter.OnAuthorization(context);

        var result = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(StatusCodes.Status403Forbidden, result.StatusCode);
    }

    [Fact]
    public void OnAuthorization_TreatsUnknownRoleAsUnprivileged()
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ScrumPulseClaimTypes.TeamId, Guid.NewGuid().ToString()),
                    new Claim(ScrumPulseClaimTypes.TeamRole, "SupremeCommander")
                ],
                authenticationType: "TestSession"))
        };

        var context = new AuthorizationFilterContext(
            new ActionContext(httpContext, new RouteData(), new ActionDescriptor()),
            []);

        new RequireScrumMasterAttribute().OnAuthorization(context);

        var result = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(StatusCodes.Status403Forbidden, result.StatusCode);
    }

    [Fact]
    public void OnAuthorization_RejectsSessionWithoutTeamClaim()
    {
        // An authenticated principal carrying no team is not a usable squad session.
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ScrumPulseClaimTypes.TeamRole, nameof(RoleType.ScrumMaster))],
                authenticationType: "TestSession"))
        };

        var context = new AuthorizationFilterContext(
            new ActionContext(httpContext, new RouteData(), new ActionDescriptor()),
            []);

        new RequireScrumMasterAttribute().OnAuthorization(context);

        var result = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(StatusCodes.Status401Unauthorized, result.StatusCode);
    }
}
