namespace ScrumPulse.Tests.AI;

using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.AI.Configuration;
using ScrumPulse.AI.Prompt;
using ScrumPulse.AI.Providers;
using ScrumPulse.AI.Retrieval;
using ScrumPulse.AI.Services;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Services;
using Xunit;

/// <summary>Checks what is actually sent to a provider.</summary>
public class PersonalDataBoundaryTests
{
    private const string MemberName = "Priya Desai";
    private const string PrivateNote = "Discuss return from medical leave";

    [Fact]
    public async Task IndividualInsight_NeverReachesAProvider()
    {
        using var dbContext = SeededDatabase(out var memberId, out _);
        var provider = new ScriptedAgentProvider(() => "ok", () => "ok");

        var result = await CreateCoach(dbContext, provider).GenerateIndividualCoachingAsync(memberId);

        Assert.Empty(provider.Requests);
        Assert.False(result.WasModelGenerated);
        Assert.Contains(MemberName, result.Title);
    }

    [Fact]
    public async Task SprintInsight_SendsNoNamesOrWellbeingRatings()
    {
        using var dbContext = SeededDatabase(out _, out var sprintId);
        var provider = new ScriptedAgentProvider(() => "ok", () => "ok");

        await CreateCoach(dbContext, provider).GenerateProjectSprintInsightsAsync(sprintId);

        var sent = string.Join('\n', provider.Requests.Select(request => request.Text));
        Assert.NotEmpty(sent);
        AssertNoPersonalData(sent);
        Assert.DoesNotContain("happiness", sent, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("rating", sent, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Chat_RemovesNamesFromTheQuestion_AndFromEveryToolResult()
    {
        using var dbContext = SeededDatabase(out _, out _);
        var provider = new ScriptedAgentProvider(dailyLimit: 10, request => request.HasToolResult
            ? new ChatMessage(ChatRole.Assistant, "ok")
            : new ChatMessage(ChatRole.Assistant, [.. request.Options!.Tools!.Select(tool => new FunctionCallContent(tool.Name, tool.Name))]));

        await CreateCoach(dbContext, provider).ProcessCopilotChatAsync(
            new CopilotChatRequest("Why is priya behind? Ask priya.desai@example.com or Desai."));

        Assert.Equal(2, provider.Requests.Count);
        Assert.Contains(PersonalDataRedactor.Placeholder, provider.Requests[0].Text);
        Assert.Contains("Open blockers: 1", provider.Requests[1].Text);
        Assert.All(provider.Requests, request => AssertNoPersonalData(request.Text + request.Options!.Instructions));
    }

    [Fact]
    public async Task ToolsAddedLater_CannotLeakNamesEither()
    {
        var provider = new ScriptedAgentProvider(dailyLimit: 10, request => request.HasToolResult
            ? new ChatMessage(ChatRole.Assistant, "ok")
            : ModelRequest.CallTool("who_is_late"));
        var careless = AIFunctionFactory.Create(() => $"{MemberName} is late", "who_is_late");

        await provider.CreateAssistants("i", "a", [careless], new PersonalDataRedactor([MemberName]).Redact)[0].Agent.RunAsync("Who?");

        Assert.Contains($"{PersonalDataRedactor.Placeholder} is late", provider.Requests[1].Text);
        AssertNoPersonalData(provider.Requests[1].Text);
    }

    [Theory]
    [InlineData(null, 1)] // Default configuration: Groq only, because Google uses what it gets on the free plan.
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public async Task StandupTranscript_IsSentOnlyToAProviderApprovedForPersonalData(bool? approved, int expectedCalls)
    {
        using var dbContext = SeededDatabase(out _, out _);
        var provider = new ScriptedAgentProvider(() => "ok", () => "ok");
        var configuration = new AgentConfiguration();
        if (approved.HasValue)
        {
            configuration.Providers.ForEach(options => options.ApprovedForPersonalData = approved.Value);
        }

        var service = new StandupTranscriptService(
            dbContext,
            provider,
            configuration,
            new TenantContext(),
            NullLogger<StandupTranscriptService>.Instance);

        await service.DraftFromTranscriptAsync(
            new DraftStandupsFromTranscriptRequest("Priya here. Yesterday I finished the migration script.", null));

        Assert.Equal(expectedCalls > 0, service.IsDraftingAvailable);
        Assert.Equal(expectedCalls, provider.Requests.Count);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task MeetingAudio_IsSentOnlyWhenTranscriptionIsApprovedForPersonalData(bool approved, int expectedCalls)
    {
        const string keyVariable = "SP_TEST_WHISPER_KEY";
        Environment.SetEnvironmentVariable(keyVariable, "key");
        try
        {
            var configuration = new AgentConfiguration();
            configuration.AudioTranscription.ApiKeyEnvironmentVariable = keyVariable;
            configuration.AudioTranscription.ApprovedForPersonalData = approved;

            using var handler = new CountingHandler();
            using var httpClient = new HttpClient(handler);
            var service = new GroqWhisperTranscriptionService(
                httpClient,
                Budgets(configuration),
                configuration,
                NullLogger<GroqWhisperTranscriptionService>.Instance);

            await service.TranscribeAsync(new MemoryStream([1, 2, 3]), "chunk.webm");

            Assert.Equal(approved, service.IsAvailable);
            Assert.Equal(expectedCalls, handler.Calls);
        }
        finally
        {
            Environment.SetEnvironmentVariable(keyVariable, null);
        }
    }

    [Theory]
    [InlineData("How is PRIYA doing?", "How is [team member] doing?")]
    [InlineData("Priya Desai's review", "[team member]'s review")]
    [InlineData("Is Björn free?", "Is [team member] free?")]
    [InlineData("What is the QA status?", "What is the QA status?")]
    [InlineData("Can the scrum board help?", "Can the scrum board help?")]
    [InlineData("Priyanka is not on this roster", "Priyanka is not on this roster")]
    public void Redactor_ReplacesRosterNamesOnly(string text, string expected)
    {
        var redactor = new PersonalDataRedactor(["Priya Desai (QA)", "Björn Åkesson"], "Scrum Master");

        Assert.Equal(expected, redactor.Redact(text));
    }

    private static void AssertNoPersonalData(string text)
    {
        Assert.DoesNotContain("Priya", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Desai", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("medical", text, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Puts a name in every free-text field the coach reads, including the sprint name.</summary>
    private static AppDbContext SeededDatabase(out Guid memberId, out Guid sprintId)
    {
        var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"privacy-{Guid.NewGuid()}")
            .Options);

        memberId = Guid.NewGuid();
        sprintId = Guid.NewGuid();

        dbContext.TeamMembers.Add(new TeamMember { Id = memberId, Name = MemberName, Role = RoleType.Developer });
        dbContext.Sprints.Add(new Sprint
        {
            Id = sprintId,
            Name = "Priya's handover sprint",
            StartDate = DateTime.UtcNow.AddDays(-3),
            EndDate = DateTime.UtcNow.AddDays(10),
            CommittedStoryPoints = 20,
            IsActive = true
        });
        dbContext.WorkItems.Add(new WorkItem { Id = Guid.NewGuid(), Title = "Task", SprintId = sprintId, AssigneeId = memberId });
        dbContext.Blockers.Add(new Blocker
        {
            Id = Guid.NewGuid(),
            Title = "Waiting for Priya, on medical leave",
            SprintId = sprintId,
            RaisedAtUtc = DateTime.UtcNow.AddHours(-12)
        });
        dbContext.Monthly1on1Feedbacks.Add(new Monthly1on1Feedback
        {
            Id = Guid.NewGuid(),
            TeamMemberId = memberId,
            HappinessIndex = 3,
            SmRating = 6,
            ActionItems = PrivateNote
        });
        dbContext.SaveChanges();

        return dbContext;
    }

    private static MicrosoftAgentService CreateCoach(AppDbContext dbContext, ScriptedAgentProvider provider) =>
        AiTestHarness.CreateService(new DeliveryMetricsRetriever(dbContext), provider);

    private static ProviderRequestBudgets Budgets(AgentConfiguration configuration) =>
        new(configuration.Providers, TimeProvider.System, NullLoggerFactory.Instance);

    private sealed class CountingHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("text") });
        }
    }
}
