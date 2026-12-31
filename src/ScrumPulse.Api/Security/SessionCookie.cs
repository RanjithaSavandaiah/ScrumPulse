namespace ScrumPulse.Api.Security;

public static class SessionCookie
{
    // Browsers only accept the __Host- prefix with Secure and without a domain, so a subdomain cannot overwrite the
    // cookie.
    public const string Name = "__Host-ScrumPulseSession";

    public const string InsecureName = "ScrumPulseSession";

    public static string ResolveName(bool isHttps) => isHttps ? Name : InsecureName;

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
