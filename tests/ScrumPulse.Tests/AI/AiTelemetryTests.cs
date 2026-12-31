namespace ScrumPulse.Tests.AI;

using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.AI;
using ScrumPulse.AI.Retrieval;
using ScrumPulse.AI.Telemetry;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

public sealed class AiTelemetryTests : IDisposable
{
    private const string Question = "What about the payment rewrite?";
    private const string Answer = "The payment rewrite is not in my data.";

    private readonly ActivitySource _testSource = new("AiTelemetryTests");
    private readonly List<Activity> _activities = [];
    private readonly ActivityListener _listener;

    public AiTelemetryTests()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is AiTelemetry.SourceName or "AiTelemetryTests",
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                lock (_activities) _activities.Add(activity);
            }
        };
        ActivitySource.AddActivityListener(_listener);
    }

    public void Dispose()
    {
        _listener.Dispose();
        _testSource.Dispose();
    }

    [Fact]
    public async Task Traces_ShowTheStepsButNeverWhatWasAskedOrAnswered()
    {
        using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"telemetry-{Guid.NewGuid()}").Options);
        var provider = new ScriptedAgentProvider(dailyLimit: 10, request => request.HasToolResult || request.Options?.Tools is not { Count: > 0 }
            ? new ChatMessage(ChatRole.Assistant, Answer)
            : ModelRequest.CallTool("get_open_blockers"));
        var service = AiTestHarness.CreateService(new DeliveryMetricsRetriever(dbContext), provider);

        // Other tests run at the same time, so only what belongs to this trace counts.
        using var test = _testSource.StartActivity("test")!;
        await service.ProcessCopilotChatAsync(new CopilotChatRequest(Question));
        await service.GenerateCompanyStrategicInsightsAsync();

        Activity[] trace;
        lock (_activities) trace = [.. _activities.Where(activity => activity.TraceId == test.TraceId)];

        var names = trace.Select(activity => activity.DisplayName).ToList();
        Assert.Contains(names, name => name.Contains("Delivery assistant", StringComparison.Ordinal));
        Assert.Contains(names, name => name.Contains("get_open_blockers", StringComparison.Ordinal));
        Assert.Contains(names, name => name.Contains("insight", StringComparison.Ordinal));

        var recorded = string.Join('\n', trace.SelectMany(activity =>
            activity.TagObjects.Concat(activity.Events.SelectMany(activityEvent => activityEvent.Tags)).Select(tag => $"{tag.Key}={tag.Value}")));
        Assert.DoesNotContain("payment", recorded, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Open blockers", recorded, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Counter_TellsWhichProviderWasUsedForWhat()
    {
        const string feature = "Telemetry test";
        var measured = new List<string>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == AiTelemetry.SourceName) meterListener.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<int>((_, value, tags, _) =>
        {
            var values = tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value?.ToString());
            if (values["feature"] == feature) measured.Add($"{value} {values["provider"]} {values["outcome"]}");
        });
        listener.Start();

        AiTelemetry.RecordAnswer(feature, "Groq", AnswerOutcome.InventedFigure);

        Assert.Equal(["1 Groq invented_figure"], measured);
    }
}
