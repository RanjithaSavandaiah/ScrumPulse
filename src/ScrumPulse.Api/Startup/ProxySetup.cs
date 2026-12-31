namespace ScrumPulse.Api.Startup;

using Microsoft.AspNetCore.HttpOverrides;

internal static class ProxySetup
{
    /// <summary>Restores the scheme and address that a proxy hides.</summary>
    public static WebApplication UseProxyHeaders(this WebApplication app)
    {
        // The proxy passes requests on as HTTP, and the session cookie has to be marked Secure.
        app.Use((context, next) =>
        {
            if (context.Request.Headers["X-Forwarded-Proto"].ToString().StartsWith("https", StringComparison.OrdinalIgnoreCase))
            {
                context.Request.Scheme = "https";
            }

            return next(context);
        });

        // All requests come from the address of the proxy, which would make everybody share one rate limit. Only set this
        // behind a proxy that overwrites the header.
        if (app.Configuration["ClientIpHeader"] is { Length: > 0 } clientIpHeader)
        {
            var forwarding = new ForwardedHeadersOptions
            {
                ForwardedHeaders = ForwardedHeaders.XForwardedFor,
                ForwardedForHeaderName = clientIpHeader
            };
            forwarding.KnownIPNetworks.Clear();
            forwarding.KnownProxies.Clear();
            app.UseForwardedHeaders(forwarding);
        }

        return app;
    }
}
