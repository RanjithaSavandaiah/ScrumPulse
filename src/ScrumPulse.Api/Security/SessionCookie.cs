namespace ScrumPulse.Api.Security;

using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.Common.Security;

public static class SessionCookie
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(12);

    // Browsers only accept the __Host- prefix with Secure and without a domain, so a subdomain cannot overwrite the
    // cookie.
    public const string Name = "__Host-ScrumPulseSession";

    public const string InsecureName = "ScrumPulseSession";

    public static string ResolveName(bool isHttps) => isHttps ? Name : InsecureName;

    public static void Issue(HttpContext httpContext, ISessionTokenIssuer tokenIssuer, TeamSession session)
    {
        var isHttps = httpContext.Request.IsHttps;
        httpContext.Response.Cookies.Append(
            ResolveName(isHttps),
            tokenIssuer.IssueToken(session, Lifetime),
            BuildOptions(isHttps, DateTimeOffset.UtcNow.Add(Lifetime)));
    }

    public static CookieOptions BuildOptions(bool isHttps, DateTimeOffset? expiresAt) => new()
    {
        HttpOnly = true,

        Secure = isHttps,

        // The UI has the same origin, so Strict works and prevents CSRF.
        SameSite = SameSiteMode.Strict,

        Path = "/",
        Expires = expiresAt,
        IsEssential = true
    };
}
