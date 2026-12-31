namespace ScrumPulse.Api.Middleware;

using System.Diagnostics;
using System.Text.RegularExpressions;

/// <summary>
/// Writes one line per request. Everything that is logged during the request carries the same correlation id, and the
/// visitor gets it too, so a report can be found in the log.
/// </summary>
public sealed partial class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    private const string CorrelationIdHeader = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext httpContext)
    {
        var correlationId = ChooseCorrelationId(httpContext.Request.Headers[CorrelationIdHeader]).ReplaceLineEndings(string.Empty);
        httpContext.Items["CorrelationId"] = correlationId;
        httpContext.Response.Headers[CorrelationIdHeader] = correlationId;

        var method = httpContext.Request.Method.ReplaceLineEndings(string.Empty);
        var path = (httpContext.Request.Path.Value ?? string.Empty).ReplaceLineEndings(string.Empty);
        var started = Stopwatch.GetTimestamp();

        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await next(httpContext);

            var statusCode = httpContext.Response.StatusCode;
            logger.Log(
                LevelFor(httpContext.Request.Path, statusCode),
                "{Method} {Path} answered {StatusCode} in {ElapsedMs} ms",
                method, path, statusCode, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }

    private static LogLevel LevelFor(PathString path, int statusCode) => statusCode switch
    {
        >= 500 => LogLevel.Error,
        StatusCodes.Status499ClientClosedRequest => LogLevel.Information,
        >= 400 => LogLevel.Warning,
        // Render asks every few seconds.
        _ when path.StartsWithSegments("/healthz") || path.StartsWithSegments("/health") => LogLevel.Debug,
        _ => LogLevel.Information
    };

    /// <summary>Anybody can send this header, so only harmless values are repeated in the log.</summary>
    private static string ChooseCorrelationId(string? requested) =>
        requested is not null && CorrelationIdPattern().IsMatch(requested) ? requested : Guid.NewGuid().ToString("N")[..12];

    [GeneratedRegex(@"\A[A-Za-z0-9-]{1,64}\z")]
    private static partial Regex CorrelationIdPattern();
}
