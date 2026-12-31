namespace ScrumPulse.Api.Startup;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using ScrumPulse.Api.Security;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.Common.Security;

internal static class CompanySignInSetup
{
    /// <summary>The squad the browser had open last.</summary>
    public const string PreferredTeam = "team";

    public static IServiceCollection AddCompanySignIn(this IServiceCollection services, CompanySignIn signIn)
    {
        services.AddSingleton(signIn);
        if (!signIn.IsEnabled) return services;

        services.AddAuthentication().AddOpenIdConnect(CompanySignIn.Scheme, options =>
        {
            options.Authority = signIn.Authority;
            options.ClientId = signIn.ClientId;
            options.ClientSecret = signIn.ClientSecret;
            options.CallbackPath = CompanySignIn.CallbackPath;
            options.ResponseType = OpenIdConnectResponseType.Code;
            options.Scope.Add("email");
            options.MapInboundClaims = false;

            // The answer comes back in the address and not in a form of another site, so the cookies can be Lax.
            options.ResponseMode = OpenIdConnectResponseMode.Query;
            options.CorrelationCookie.SameSite = SameSiteMode.Lax;
            options.NonceCookie.SameSite = SameSiteMode.Lax;

            // Required, but never used: the session cookie is issued below.
            options.SignInScheme = JwtBearerDefaults.AuthenticationScheme;

            options.Events.OnTicketReceived = StartSessionAsync;
            options.Events.OnAccessDenied = denied =>
            {
                denied.HandleResponse();
                denied.Response.Redirect(CompanySignInResult.Failed);
                return Task.CompletedTask;
            };
            options.Events.OnRemoteFailure = failure =>
            {
                LoggerOf(failure.HttpContext).LogWarning(failure.Failure, "Sign-in with a company account failed");
                failure.HandleResponse();
                failure.Response.Redirect(CompanySignInResult.Failed);
                return Task.CompletedTask;
            };
        });

        return services;
    }

    private static async Task StartSessionAsync(TicketReceivedContext ticket)
    {
        ticket.HandleResponse();

        var httpContext = ticket.HttpContext;
        var preferredTeam = ticket.Properties?.Items.TryGetValue(PreferredTeam, out var id) == true && Guid.TryParse(id, out var teamId)
            ? teamId
            : (Guid?)null;
        var session = await CompanyAccount.From(ticket.Principal!)
            .FindSessionAsync(httpContext.RequestServices.GetRequiredService<IAppDbContext>(), preferredTeam, httpContext.RequestAborted);

        if (session is null)
        {
            // Without the address, which is personal data.
            LoggerOf(httpContext).LogWarning("A company account signed in that is not on the roster of any squad, or twice on one");
            ticket.Response.Redirect(CompanySignInResult.NotOnRoster);
            return;
        }

        SessionCookie.Issue(httpContext, httpContext.RequestServices.GetRequiredService<ISessionTokenIssuer>(), session.Value);
        LoggerOf(httpContext).LogInformation("Squad session issued for team {TeamId} with role {Role} by company account", session.Value.TeamId, session.Value.Role);
        ticket.Response.Redirect(CompanySignInResult.Success);
    }

    private static ILogger LoggerOf(HttpContext httpContext) =>
        httpContext.RequestServices.GetRequiredService<ILogger<CompanySignIn>>();
}

/// <summary>Where the browser goes afterwards. The app explains the reason.</summary>
internal static class CompanySignInResult
{
    public const string Success = "/app";
    public const string Failed = "/app?signIn=failed";
    public const string NotOnRoster = "/app?signIn=not-on-roster";
}
