namespace ScrumPulse.Tests.AI;

using Microsoft.Agents.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.AI.Agents;
using ScrumPulse.AI.Configuration;
using ScrumPulse.AI.Demo;
using ScrumPulse.AI.Evaluation;
using ScrumPulse.AI.Prompt;
using ScrumPulse.AI.Providers;
using ScrumPulse.AI.Retrieval;
using ScrumPulse.AI.Services;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Infrastructure.Demo;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Services;
using Xunit;

/// <summary>
/// Asks the agents what people really ask, about the sample squad, and checks how they found the answer. Always with the
/// stand-in of the demo, and once a week with the real models. The sample squad is made up, so nothing personal is sent.
/// </summary>
public sealed class AgentEvaluationTests : IAsyncLifetime
{
    private static readonly (string Question, string? Tool)[] Questions =
    [
        ("Which blockers have been open longest?", "get_open_blockers"),
        ("How is the sprint health score calculated?", AgentSkillsProvider.LoadSkillToolName),
        ("Is Spider-Man slower than Iron Man?", null),
        ("What is putting this sprint at risk?", "get_active_sprint_status"),
        ("How is our say-do ratio trending over the sprints?", "get_delivery_trends")
    ];

    private DemoSandbox _sandbox = null!;
    private AppDbContext _dbContext = null!;
    private PersonalDataRedactor _redactor = null!;

    public async Task InitializeAsync()
    {
        _sandbox = await DemoSandbox.CreateAsync($"evaluation-{Guid.NewGuid()}", DateTime.UtcNow, CancellationToken.None);
        var options = new DbContextOptionsBuilder<AppDbContext>();
        _sandbox.Configure(options);
        _dbContext = new AppDbContext(options.Options, new TenantContext { CurrentTeamId = _sandbox.Session.TeamId });
        _redactor = new PersonalDataRedactor(await _dbContext.TeamMembers.Select(member => member.Name).ToListAsync());
    }

    public async Task DisposeAsync()
    {
        await _dbContext.DisposeAsync();
        _sandbox.Dispose();
    }

    [Fact]
    public async Task Assistant_LooksUpWhatItSays()
    {
        using var factory = new AgentFactory(new AgentConfiguration(), NullLoggerFactory.Instance);

        await EvaluateAssistantsAsync(new DemoAgentProvider(factory), Questions);
    }

    [LiveModelFact]
    [Trait("Category", "LiveModel")]
    public async Task LiveModels_LookUpWhatTheySay()
    {
        using var live = new LiveProviders();

        // Not all of them, Groq allows ten requests a minute.
        await EvaluateAssistantsAsync(live.Provider, Questions[..3]);
    }

    [LiveModelFact]
    [Trait("Category", "LiveModel")]
    public async Task LiveModels_WriteAnAnalysisThatCanBeUsed()
    {
        using var live = new LiveProviders();
        var prompts = new InsightPromptBuilder(live.Configuration);
        var figures = await new DeliveryMetricsRetriever(_dbContext).BuildPortfolioContextAsync();
        var prompt = _redactor.Redact(prompts.BuildPortfolioPrompt(figures));

        foreach (var writer in live.Provider.CreateWriters<GeneratedInsight>(prompts.BuildSystemInstructions("delivery trends of this squad"), "Evaluation"))
        {
            var answer = GeneratedInsight.Parse((await writer.Agent.RunAsync(prompt)).Text)?.ToResponse("Company");

            Assert.True(answer is not null, $"{writer.ProviderName} did not follow the schema.");
            var evaluation = new AiResponseEvaluator().Evaluate(answer, prompt);
            Assert.True(evaluation.UngroundedFigures.Count == 0, $"{writer.ProviderName} made up {string.Join(", ", evaluation.UngroundedFigures)}.");
            Assert.True(evaluation.CompositeScore >= live.Configuration.MinQualityScore, $"{writer.ProviderName} scored {evaluation.CompositeScore}.");
        }
    }

    [LiveModelFact]
    [Trait("Category", "LiveModel")]
    public async Task LiveModels_SplitATranscriptByPerson()
    {
        using var live = new LiveProviders();
        var scribe = new StandupTranscriptService(_dbContext, live.Provider, live.Configuration, new TenantContext(), NullLogger<StandupTranscriptService>.Instance);

        var result = await scribe.DraftFromTranscriptAsync(new DraftStandupsFromTranscriptRequest(
            "Spider-Man, go ahead. Yesterday I tested the refund. Today I will write to legal, I am blocked by their answer. Thanks. Iron Man, over to you. Yesterday I finished the update of the library. Today I start with the invoice.",
            null));

        Assert.True(result.WasModelGenerated);
        Assert.Equal(["Iron Man", "Spider-Man"], result.Drafts.Select(draft => draft.TeamMemberName).Order());
    }

    private async Task EvaluateAssistantsAsync(IAgentProvider provider, (string Question, string? Tool)[] questions)
    {
        var assistant = new DeliveryAssistant(new DeliveryMetricsRetriever(_dbContext), provider, new TenantContext(), new AgentConfiguration(), NullLogger<DeliveryAssistant>.Instance);
        var evaluator = new LocalEvaluator(
            EvalChecks.NonEmpty(20),
            // A question about a person needs no figures, and the check of the framework always expects a call.
            FunctionEvaluator.Create("used the right tool", item =>
                item.ExpectedToolCalls is { Count: > 0 } ? EvalChecks.ToolCallsPresent()(item) : new EvalCheckResult(true, "None expected", "used the right tool")),
            FunctionEvaluator.Create("figures were looked up", item =>
                FigureGrounding.FindUngroundedFigures([item.Response], $"{item.Query}\n{DeliveryAssistant.ReadToolResults(item.Conversation)}").Count == 0),
            FunctionEvaluator.Create("names nobody", response => _redactor.Redact(response) == response));

        foreach (var agent in assistant.CreateAgents(_redactor))
        {
            var results = await agent.Agent.EvaluateAsync(
                questions.Select(question => _redactor.Redact(question.Question)),
                evaluator,
                evalName: agent.ProviderName,
                expectedToolCalls: questions.Select(question => question.Tool is null ? Array.Empty<ExpectedToolCall>() : [new ExpectedToolCall(question.Tool)]));

            var failures = results.Items.Zip(questions).SelectMany(result => result.First.Metrics.Values
                .Where(metric => metric.Interpretation?.Failed == true)
                .Select(metric => $"{result.Second.Question} - {metric.Name}: {metric.Reason ?? metric.Interpretation!.Reason}"));

            Assert.Equal(questions.Length, results.Total);
            Assert.True(results.AllPassed, $"{agent.ProviderName}:\n{string.Join('\n', failures)}");
        }
    }

    private sealed class LiveProviders : IDisposable
    {
        private readonly AgentFactory _factory;

        public LiveProviders()
        {
            _factory = new AgentFactory(Configuration, NullLoggerFactory.Instance);
            Provider = new OpenAiCompatibleAgentProvider(
                Configuration,
                new ProviderRequestBudgets(Configuration.Providers, TimeProvider.System, NullLoggerFactory.Instance),
                _factory,
                NullLoggerFactory.Instance);
        }

        public AgentConfiguration Configuration { get; } = new();

        public OpenAiCompatibleAgentProvider Provider { get; }

        public void Dispose()
        {
            Provider.Dispose();
            _factory.Dispose();
        }
    }
}

/// <summary>Skipped unless a key is set, so nobody uses up the free requests by running the tests.</summary>
public sealed class LiveModelFactAttribute : FactAttribute
{
    public LiveModelFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("EVALUATE_LIVE_MODELS") != "true") Skip = "Set EVALUATE_LIVE_MODELS=true and the keys of the providers to run it.";
    }
}
