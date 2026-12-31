namespace ScrumPulse.Api.Startup;

using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;
using ScrumPulse.Api.Security;

/// <summary>Compression, caching and which other sites may read a response.</summary>
internal static class ResponseSetup
{
    public static IServiceCollection AddResponseHandling(this IServiceCollection services, IConfiguration configuration, bool isDevelopment)
    {
        services.AddResponseCompression(compressionOptions =>
        {
            // Off by default because of BREACH. The session cookie is SameSite=Strict, so other sites only get anonymous
            // responses.
            compressionOptions.EnableForHttps = true;
            compressionOptions.Providers.Add<BrotliCompressionProvider>();
            compressionOptions.Providers.Add<GzipCompressionProvider>();
            compressionOptions.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(
                ["application/json", "application/problem+json"]);
        });

        // About half the size of Fastest on a long list of work items, for roughly a millisecond per hundred items.
        services.Configure<BrotliCompressionProviderOptions>(options =>
            options.Level = CompressionLevel.Optimal);
        services.Configure<GzipCompressionProviderOptions>(options =>
            options.Level = CompressionLevel.Optimal);

        services.AddCors(corsOptions =>
        {
            corsOptions.AddPolicy("Production", corsPolicy =>
            {
                var allowedOrigins = configuration.GetSection("AllowedOrigins").Get<string[]>()
                    ?? ["https://scrumpulse.onrender.com"];

                corsPolicy.WithOrigins(allowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials()
                    .SetPreflightMaxAge(TimeSpan.FromHours(1));
            });

            // AllowAnyOrigin does not work together with AllowCredentials.
            if (isDevelopment)
            {
                corsOptions.AddPolicy("Development", corsPolicy =>
                    corsPolicy.WithOrigins("http://localhost:4200")
                        .AllowAnyHeader()
                        .AllowAnyMethod()
                        .AllowCredentials());
            }
        });

        // All keyed by squad, see TenantOutputCachePolicy.
        services.AddOutputCache(options =>
        {
            options.AddBasePolicy(policy => policy.AddPolicy<TenantOutputCachePolicy>(), excludeDefaultPolicy: true);
            options.AddPolicy("ExecutiveReports", new TenantOutputCachePolicy(TimeSpan.FromSeconds(30)));
            options.AddPolicy("ShortLived", new TenantOutputCachePolicy(TimeSpan.FromSeconds(10)));
        });

        return services;
    }
}
