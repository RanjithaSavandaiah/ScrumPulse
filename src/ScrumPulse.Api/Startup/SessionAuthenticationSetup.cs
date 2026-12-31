namespace ScrumPulse.Api.Startup;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using ScrumPulse.Api.Security;
using ScrumPulse.Infrastructure.Demo;
using ScrumPulse.Infrastructure.Security;

/// <summary>Reads the session from its cookie, and requires one everywhere unless an endpoint opts out.</summary>
internal static class SessionAuthenticationSetup
{
    public static IServiceCollection AddSessionAuthentication(this IServiceCollection services, SessionSigningKey signingKey)
    {
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(jwtOptions =>
            {
                jwtOptions.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = JwtSessionTokenIssuer.Issuer,
                    ValidateAudience = true,
                    ValidAudience = JwtSessionTokenIssuer.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = signingKey.Key,
                    ValidateLifetime = true,

                    // The default lets expired tokens live five minutes longer.
                    ClockSkew = TimeSpan.Zero
                };

                jwtOptions.Events = new JwtBearerEvents
                {
                    // JwtBearer only looks at the Authorization header, and the token is in a cookie.
                    OnMessageReceived = messageContext =>
                    {
                        if (messageContext.HttpContext.RequestServices.GetRequiredService<DemoContext>().Sandbox is { } sandbox)
                        {
                            messageContext.Principal = sandbox.Session.ToPrincipal(messageContext.Scheme.Name);
                            messageContext.Success();
                            return Task.CompletedTask;
                        }

                        var cookieName = SessionCookie.ResolveName(messageContext.Request.IsHttps);

                        if (messageContext.Request.Cookies.TryGetValue(cookieName, out var token) &&
                            !string.IsNullOrWhiteSpace(token))
                        {
                            messageContext.Token = token;
                        }

                        return Task.CompletedTask;
                    },

                    // Treated as anonymous. The reason is not returned, it would help an attacker.
                    OnAuthenticationFailed = failureContext =>
                    {
                        failureContext.NoResult();
                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorizationBuilder()
            // Everything needs a session unless it says [AllowAnonymous].
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build());

        return services;
    }
}
