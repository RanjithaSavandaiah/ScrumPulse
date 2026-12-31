namespace ScrumPulse.Tests.Api;

using System.Collections.Concurrent;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Trace;
using Xunit;

public sealed class TelemetryApiTests
{
    [Fact]
    public async Task Traces_AreSentToTheConfiguredCollector_WithoutHealthChecks()
    {
        ConcurrentBag<string> received = [];
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var collector = builder.Build();
        collector.MapPost("/{**path}", async (HttpRequest request) =>
        {
            using var reader = new StreamReader(request.Body, Encoding.Latin1);
            received.Add($"{request.Path} {await reader.ReadToEndAsync()}");
        });
        await collector.StartAsync();

        await using var factory = new ReportingFactory(collector.Urls.First());
        using var client = factory.CreateClient();
        await client.GetAsync("/api/auth/session");
        await client.GetAsync("/healthz");
        factory.Services.GetRequiredService<TracerProvider>().ForceFlush(10_000);

        var traces = string.Join('\n', received.Where(request => request.StartsWith("/v1/traces", StringComparison.Ordinal)));
        Assert.Contains("scrumpulse", traces);
        Assert.Contains("api/auth/session", traces);
        Assert.DoesNotContain("healthz", traces);
    }

    [Fact]
    public async Task NothingIsCollected_WithoutACollector()
    {
        await using var factory = new ApiFactory();

        Assert.Null(factory.Services.GetService<TracerProvider>());
    }

    private sealed class ReportingFactory(string collectorUrl) : ApiFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", collectorUrl);
            builder.UseSetting("OTEL_EXPORTER_OTLP_PROTOCOL", "http/protobuf");
        }
    }
}
