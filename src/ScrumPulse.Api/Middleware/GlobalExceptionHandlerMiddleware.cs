namespace ScrumPulse.Api.Middleware;

using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

/// <summary>Turns exceptions into ProblemDetails with a fitting status code.</summary>
public class GlobalExceptionHandlerMiddleware(RequestDelegate next, ILogger<GlobalExceptionHandlerMiddleware> logger, IHostEnvironment environment)
{
    private const string SafeMessage = "An internal error occurred. Please contact system support.";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false // compact for production
    };

    public async Task InvokeAsync(HttpContext httpContext)
    {
        try
        {
            await next(httpContext);
        }
        catch (Exception unhandledException)
        {
            var correlationId = httpContext.Items["CorrelationId"]?.ToString() ?? "unknown";
            var method = httpContext.Request.Method.ReplaceLineEndings(string.Empty);
            var path = (httpContext.Request.Path.Value ?? string.Empty).ReplaceLineEndings(string.Empty);

            // Only what we have to repair is an error. The others are the caller's, or a visitor who left.
            var level = ClassifyException(unhandledException).StatusCode switch
            {
                >= 500 => LogLevel.Error,
                StatusCodes.Status499ClientClosedRequest => LogLevel.Information,
                _ => LogLevel.Warning
            };
            logger.Log(level, unhandledException, "{ExceptionType} during {Method} {Path}", unhandledException.GetType().Name, method, path);

            // Part of the answer has been sent, so it cannot become an error page any more.
            if (httpContext.Response.HasStarted) throw;

            await HandleExceptionAsync(httpContext, unhandledException, correlationId);
        }
    }

    private Task HandleExceptionAsync(HttpContext httpContext, Exception exception, string correlationId)
    {
        var (statusCode, title) = ClassifyException(exception);

        httpContext.Response.ContentType = "application/problem+json";
        httpContext.Response.StatusCode = statusCode;

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Type = $"https://httpstatuses.com/{statusCode}",
            Title = title,
            Detail = environment.IsDevelopment()
                ? exception.Message
                : statusCode == (int)HttpStatusCode.InternalServerError ? SafeMessage : SanitizeErrorDetail(exception.Message),
            Instance = httpContext.Request.Path
        };

        problemDetails.Extensions["correlationId"] = correlationId;
        problemDetails.Extensions["timestamp"] = DateTime.UtcNow.ToString("O");

        if (environment.IsDevelopment())
        {
            problemDetails.Extensions["stackTrace"] = exception.StackTrace;
            problemDetails.Extensions["exceptionType"] = exception.GetType().FullName;
        }

        var jsonResponse = JsonSerializer.Serialize(problemDetails, JsonOptions);
        return httpContext.Response.WriteAsync(jsonResponse);
    }

    private static (int StatusCode, string Title) ClassifyException(Exception exception) => exception switch
    {
        BadHttpRequestException badRequest =>
            (badRequest.StatusCode, "The request is too large or not valid."),

        ArgumentException or ArgumentNullException =>
            ((int)HttpStatusCode.BadRequest, "Invalid request parameters."),

        KeyNotFoundException =>
            ((int)HttpStatusCode.NotFound, "The requested resource was not found."),

        DbUpdateConcurrencyException =>
            ((int)HttpStatusCode.Conflict, "Somebody else just changed this. Refresh and try again."),

        InvalidOperationException =>
            ((int)HttpStatusCode.Conflict, "The operation could not be completed due to a conflict."),

        UnauthorizedAccessException =>
            ((int)HttpStatusCode.Forbidden, "Access to this resource is denied."),

        OperationCanceledException =>
            (499, "The request was cancelled by the client."), // nginx-style

        TimeoutException =>
            ((int)HttpStatusCode.GatewayTimeout, "The operation timed out."),

        _ => ((int)HttpStatusCode.InternalServerError, "An unexpected error occurred while processing your request.")
    };

    /// <summary>Hides SQL and connection strings in production.</summary>
    private static string SanitizeErrorDetail(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return SafeMessage;

        ReadOnlySpan<string> sensitivePatterns =
        [
            "SELECT", "INSERT", "UPDATE", "DELETE", "FROM",
            "EntityFrameworkCore", "DbContext", "SqlException",
            "NpgsqlException", "connection string", "Host=",
            "Password=", "Data Source=", "StackTrace", "at System.",
            "at Microsoft.", "at ScrumPulse."
        ];

        foreach (var pattern in sensitivePatterns)
        {
            if (message.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                return SafeMessage;
        }

        return message;
    }
}
