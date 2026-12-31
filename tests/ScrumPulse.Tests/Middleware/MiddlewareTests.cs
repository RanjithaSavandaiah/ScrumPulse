namespace ScrumPulse.Tests.Middleware;

using Microsoft.AspNetCore.Http;
using System.Security.Claims;
using ScrumPulse.Api.Middleware;
using ScrumPulse.Application.Common.Security;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Services;
using Xunit;

public class SecurityHeadersMiddlewareTests
{
    [Fact]
    public async Task InvokeAsync_SetsAllOwaspSecurityHeaders()
    {
        var middleware = new SecurityHeadersMiddleware(_ => Task.CompletedTask);
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        var headers = context.Response.Headers;
        Assert.Equal("nosniff", headers["X-Content-Type-Options"]);
        Assert.Equal("DENY", headers["X-Frame-Options"]);
        Assert.Equal("0", headers["X-XSS-Protection"]);
        Assert.Equal("same-origin", headers["Cross-Origin-Opener-Policy"]);
        Assert.Contains("max-age=31536000", headers["Strict-Transport-Security"].ToString());
        Assert.Equal("strict-origin-when-cross-origin", headers["Referrer-Policy"]);
        Assert.Contains("default-src 'self'", headers["Content-Security-Policy"].ToString());
        Assert.Contains("camera=()", headers["Permissions-Policy"].ToString());
        Assert.Contains("microphone=(self)", headers["Permissions-Policy"].ToString());
        Assert.Contains("geolocation=()", headers["Permissions-Policy"].ToString());
    }

    [Theory]
    [InlineData("/app")]
    [InlineData("/app/board-connection")]
    [InlineData("/demo")]
    [InlineData("/api/workitems")]
    [InlineData("/")]
    [InlineData("/no-such-page")]
    public async Task InvokeAsync_KeepsOtherSitesOut(string path)
    {
        var policy = await PolicyForAsync(path);

        Assert.Contains("script-src 'self' 'sha256-abc=';", policy);
        Assert.Contains("connect-src 'self' blob: data:;", policy);
        Assert.Contains("require-trusted-types-for 'script';", policy);
        Assert.DoesNotContain("https:", policy);
        Assert.DoesNotContain("unsafe-eval", policy);
    }

    [Theory]
    [InlineData("/api/workitems", "no-store")]
    [InlineData("/about", "")]
    public async Task InvokeAsync_KeepsAnswersOfTheApiOutOfTheBrowserCache(string path, string expected)
    {
        var context = new DefaultHttpContext { Request = { Path = path } };

        await new SecurityHeadersMiddleware(_ => Task.CompletedTask).InvokeAsync(context);

        Assert.Equal(expected, context.Response.Headers.CacheControl.ToString());
        Assert.Equal("same-origin", context.Response.Headers["Cross-Origin-Resource-Policy"]);
    }

    private static async Task<string> PolicyForAsync(string path)
    {
        var context = new DefaultHttpContext { Request = { Path = path } };
        await new SecurityHeadersMiddleware(_ => Task.CompletedTask, "'sha256-abc='").InvokeAsync(context);
        return context.Response.Headers["Content-Security-Policy"].ToString();
    }

    [Fact]
    public async Task InvokeAsync_SuppressesServerFingerprinting()
    {
        var middleware = new SecurityHeadersMiddleware(_ => Task.CompletedTask);
        var context = new DefaultHttpContext();

        context.Response.Headers["X-Powered-By"] = "ASP.NET";
        context.Response.Headers["Server"] = "Kestrel";

        await middleware.InvokeAsync(context);

        Assert.False(context.Response.Headers.ContainsKey("X-Powered-By"));
        Assert.False(context.Response.Headers.ContainsKey("Server"));
    }

    [Fact]
    public async Task InvokeAsync_CallsNextMiddleware()
    {
        var nextCalled = false;
        var middleware = new SecurityHeadersMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(new DefaultHttpContext());

        Assert.True(nextCalled);
    }
}

public class SessionContextMiddlewareTests
{
    private static ClaimsPrincipal CreateSessionPrincipal(Guid teamId, string displayName) =>
        new(new ClaimsIdentity(
            [
                new Claim(ScrumPulseClaimTypes.TeamId, teamId.ToString()),
                new Claim(ScrumPulseClaimTypes.TeamRole, nameof(RoleType.Developer)),
                new Claim(ScrumPulseClaimTypes.DisplayName, displayName)
            ],
            authenticationType: "TestSession"));

    [Fact]
    public async Task InvokeAsync_ResolvesTenantFromSessionToken()
    {
        var teamId = Guid.NewGuid();
        var tenantContext = new TenantContext();
        var middleware = new SessionContextMiddleware(_ => Task.CompletedTask);
        var context = new DefaultHttpContext { User = CreateSessionPrincipal(teamId, "Ranjitha") };

        await middleware.InvokeAsync(context, tenantContext);

        Assert.Equal(teamId, tenantContext.CurrentTeamId);
        Assert.Equal("Ranjitha", tenantContext.CurrentUser);
    }

    [Fact]
    public async Task InvokeAsync_IgnoresTeamIdHeader()
    {
        // Naming someone else's squad in a header must have no effect.
        var sessionTeamId = Guid.NewGuid();
        var otherTeamId = Guid.NewGuid();
        var tenantContext = new TenantContext();
        var middleware = new SessionContextMiddleware(_ => Task.CompletedTask);

        var context = new DefaultHttpContext { User = CreateSessionPrincipal(sessionTeamId, "Ranjitha") };
        context.Request.Headers["X-Team-Id"] = otherTeamId.ToString();
        context.Request.QueryString = new QueryString($"?teamId={otherTeamId}");

        await middleware.InvokeAsync(context, tenantContext);

        Assert.Equal(sessionTeamId, tenantContext.CurrentTeamId);
        Assert.NotEqual(otherTeamId, tenantContext.CurrentTeamId);
    }

    [Fact]
    public async Task InvokeAsync_IgnoresUserNameHeader()
    {
        // Audit attribution must not be forgeable, or the trail is worthless.
        var tenantContext = new TenantContext();
        var middleware = new SessionContextMiddleware(_ => Task.CompletedTask);

        var context = new DefaultHttpContext { User = CreateSessionPrincipal(Guid.NewGuid(), "Ranjitha") };
        context.Request.Headers["X-User-Name"] = "Someone Else";

        await middleware.InvokeAsync(context, tenantContext);

        Assert.Equal("Ranjitha", tenantContext.CurrentUser);
    }

    [Fact]
    public async Task InvokeAsync_LeavesTenantUnsetForAnonymousCaller()
    {
        var tenantContext = new TenantContext();
        var middleware = new SessionContextMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(new DefaultHttpContext(), tenantContext);

        Assert.Null(tenantContext.CurrentTeamId);
        Assert.Null(tenantContext.CurrentUser);
    }

    [Fact]
    public async Task InvokeAsync_RejectsSessionCarryingEmptyTeamId()
    {
        var tenantContext = new TenantContext();
        var middleware = new SessionContextMiddleware(_ => Task.CompletedTask);
        var context = new DefaultHttpContext { User = CreateSessionPrincipal(Guid.Empty, "Ranjitha") };

        await middleware.InvokeAsync(context, tenantContext);

        Assert.Null(tenantContext.CurrentTeamId);
    }

    [Fact]
    public async Task InvokeAsync_CallsNextMiddleware()
    {
        var nextCalled = false;
        var middleware = new SessionContextMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(new DefaultHttpContext(), new TenantContext());

        Assert.True(nextCalled);
    }
}
