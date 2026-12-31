namespace ScrumPulse.Api.Startup;

using System.Threading.RateLimiting;
using ScrumPulse.Application.Common.Security;

/// <summary>How often one visitor, or one squad for AI, may call the API.</summary>
internal static class RateLimitSetup
{
    public static IServiceCollection AddRateLimits(this IServiceCollection services, bool isDevelopment)
    {
        services.AddRateLimiter(rateLimiterOptions =>
        {
            rateLimiterOptions.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            rateLimiterOptions.AddPolicy("global", context =>
            {
                var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetSlidingWindowLimiter(clientIp, _ => new SlidingWindowRateLimiterOptions
                {
                    // Opening the app takes about 20 requests, and a whole office can share one address.
                    PermitLimit = isDevelopment ? 2000 : 300,
                    Window = TimeSpan.FromMinutes(1),
                    SegmentsPerWindow = 6,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    QueueLimit = 10
                });
            });

            // Five attempts a minute for the endpoints that check a secret. X-Test-Rate-Limit only works in development.
            rateLimiterOptions.AddPolicy("auth", context =>
            {
                var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                if (isDevelopment && context.Request.Headers.ContainsKey("X-Test-Rate-Limit"))
                {
                    return RateLimitPartition.GetFixedWindowLimiter("test-auth-partition", _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 3,
                        Window = TimeSpan.FromMinutes(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    });
                }

                var endpoint = context.Request.Path.Value?.ToLowerInvariant() ?? string.Empty;
                var isVerifyPin = endpoint.Contains("verify-pin");

                // The e2e tests sign in many times from one address, so joining is not limited in development.
                // The PIN is limited everywhere, in development per second instead of per minute.
                var permitLimit = isDevelopment && !isVerifyPin ? 500 : 5;
                var window = isDevelopment && isVerifyPin
                    ? TimeSpan.FromSeconds(1)
                    : TimeSpan.FromMinutes(1);

                var partitionKey = $"{clientIp}:{endpoint}";

                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = window,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    QueueLimit = 0
                });
            });

            // Per squad, because the daily allowance of the AI provider is shared by everybody.
            rateLimiterOptions.AddPolicy("ai", context =>
            {
                var partitionKey = context.User.Identity?.IsAuthenticated == true
                    ? $"team:{context.User.FindFirst(ScrumPulseClaimTypes.TeamId)?.Value}"
                    : $"ip:{context.Connection.RemoteIpAddress}";

                return RateLimitPartition.GetTokenBucketLimiter(partitionKey, _ => new TokenBucketRateLimiterOptions
                {
                    TokenLimit = isDevelopment ? 100 : 20,
                    ReplenishmentPeriod = TimeSpan.FromMinutes(1),
                    TokensPerPeriod = 10,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    QueueLimit = 5
                });
            });
        });

        return services;
    }
}
