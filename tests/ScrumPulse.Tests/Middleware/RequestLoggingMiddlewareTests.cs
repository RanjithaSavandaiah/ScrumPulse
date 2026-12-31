namespace ScrumPulse.Tests.Middleware;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ScrumPulse.Api.Middleware;
using Xunit;

public sealed class RequestLoggingMiddlewareTests
{
    private readonly RecordingLogger _logger = new();

    [Theory]
    [InlineData("/api/workitems", 200, LogLevel.Information)]
    [InlineData("/api/workitems", 404, LogLevel.Warning)]
    [InlineData("/api/workitems", 499, LogLevel.Information)]
    [InlineData("/api/workitems", 500, LogLevel.Error)]
    [InlineData("/healthz", 200, LogLevel.Debug)]
    [InlineData("/health", 503, LogLevel.Error)]
    public async Task Request_IsLoggedOnceAtTheLevelItDeserves(string path, int statusCode, LogLevel expected)
    {
        await RequestAsync(path, statusCode: statusCode);

        var (level, message) = Assert.Single(_logger.Lines);
        Assert.Equal(expected, level);
        Assert.StartsWith($"GET {path} answered {statusCode} in ", message);
    }

    [Fact]
    public async Task CorrelationId_OfTheCallerIsUsedAndReturned()
    {
        var response = await RequestAsync("/api/workitems", "order-42");

        Assert.Equal("order-42", response.Headers["X-Correlation-Id"]);
        Assert.Equal("order-42", Assert.Single(_logger.CorrelationIds));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("42\r\nGET /admin answered 200")]
    [InlineData("42\n")]
    [InlineData("<script>")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task CorrelationId_ThatCouldForgeALogLineIsReplaced(string? requested)
    {
        var response = await RequestAsync("/api/workitems", requested);

        Assert.Matches(@"\A[0-9a-f]{12}\z", response.Headers["X-Correlation-Id"].ToString());
        Assert.Equal(response.Headers["X-Correlation-Id"].ToString(), Assert.Single(_logger.CorrelationIds));
    }

    [Theory]
    [InlineData(typeof(KeyNotFoundException), LogLevel.Warning)]
    [InlineData(typeof(OperationCanceledException), LogLevel.Information)]
    [InlineData(typeof(NotSupportedException), LogLevel.Error)]
    public async Task Exception_IsLoggedOnceAndIsAnErrorOnlyWhenWeHaveToRepairIt(Type exception, LogLevel expected)
    {
        var handler = new GlobalExceptionHandlerMiddleware(
            _ => throw (Exception)Activator.CreateInstance(exception)!, new LoggerFor<GlobalExceptionHandlerMiddleware>(_logger), new ProductionEnvironment());

        await handler.InvokeAsync(new DefaultHttpContext());

        Assert.Equal(expected, Assert.Single(_logger.Lines).Level);
    }

    [Fact]
    public async Task Exception_AfterTheAnswerHasStartedIsPassedOn()
    {
        var context = new DefaultHttpContext();
        context.Features.Set<IHttpResponseFeature>(new StartedResponse());
        var handler = new GlobalExceptionHandlerMiddleware(
            _ => throw new NotSupportedException(), new LoggerFor<GlobalExceptionHandlerMiddleware>(_logger), new ProductionEnvironment());

        await Assert.ThrowsAsync<NotSupportedException>(() => handler.InvokeAsync(context));

        Assert.Single(_logger.Lines);
    }

    private async Task<HttpResponse> RequestAsync(string path, string? correlationId = null, int statusCode = 200)
    {
        var context = new DefaultHttpContext { Request = { Method = "GET", Path = path } };
        if (correlationId is not null) context.Request.Headers["X-Correlation-Id"] = correlationId;

        await new RequestLoggingMiddleware(
            httpContext =>
            {
                httpContext.Response.StatusCode = statusCode;
                return Task.CompletedTask;
            },
            new LoggerFor<RequestLoggingMiddleware>(_logger)).InvokeAsync(context);

        return context.Response;
    }

    private sealed class RecordingLogger
    {
        public List<(LogLevel Level, string Message)> Lines { get; } = [];

        public List<string> CorrelationIds { get; } = [];
    }

    private sealed class LoggerFor<T>(RecordingLogger recording) : ILogger<T>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            if (state is Dictionary<string, object> values) recording.CorrelationIds.Add((string)values["CorrelationId"]);
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            recording.Lines.Add((logLevel, formatter(state, exception)));
    }

    private sealed class StartedResponse : HttpResponseFeature
    {
        public override bool HasStarted => true;
    }

    private sealed class ProductionEnvironment : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "Tests";
        public string WebRootPath { get; set; } = string.Empty;
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
