namespace ScrumPulse.Api.Middleware;

using ScrumPulse.Api.Security;

public class SecurityHeadersMiddleware(RequestDelegate next, string appInlineScripts = "")
{
    /// <summary>The strict one is for everything. Public pages replace it with their own, see <see cref="PublicSite"/>.</summary>
    private readonly string _policy = ContentSecurityPolicy.WithoutOtherSites(appInlineScripts);

    public Task InvokeAsync(HttpContext httpContext)
    {
        var headers = httpContext.Response.Headers;

        headers["X-Content-Type-Options"] = "nosniff";

        headers["X-Frame-Options"] = "DENY";

        // Off, the old filter had security holes of its own.
        headers["X-XSS-Protection"] = "0";

        headers["Cross-Origin-Opener-Policy"] = "same-origin";

        headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";

        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";

        headers["Content-Security-Policy"] = _policy;

        // Other sites cannot use these files or answers.
        headers["Cross-Origin-Resource-Policy"] = "same-origin";

        // Answers of the API show people's data, which must not stay on a shared computer.
        if (httpContext.Request.Path.StartsWithSegments("/api")) headers.CacheControl = "no-store";

        // The microphone is for dictation and voice standup.
        headers["Permissions-Policy"] = "camera=(), microphone=(self), geolocation=()";

        headers.Remove("X-Powered-By");
        headers.Remove("Server");

        httpContext.Response.OnStarting(() =>
        {
            httpContext.Response.Headers.Remove("X-Powered-By");
            httpContext.Response.Headers.Remove("Server");
            return Task.CompletedTask;
        });

        return next(httpContext);
    }
}
