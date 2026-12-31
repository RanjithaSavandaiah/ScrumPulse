namespace ScrumPulse.Tests.AI;

using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.AI.Configuration;
using ScrumPulse.AI.Evaluation;
using ScrumPulse.AI.Providers;
using ScrumPulse.AI.Retrieval;
using ScrumPulse.AI.Services;
using ScrumPulse.AI.Strategies;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Services;

/// <summary>Tests never call a model. Without a provider the service uses its rule-based analysis.</summary>
internal static class AiTestHarness
{
    /// <summary>Creates the service wired to the supplied context, with inference disabled.</summary>
    internal static MicrosoftAgentService CreateService(
        AppDbContext dbContext,
        IIdempotencyStore? responseCache = null,
        AgentConfiguration? configuration = null)
    {
        var agentConfiguration = configuration ?? new AgentConfiguration();

        return new MicrosoftAgentService(
            new DeliveryMetricsRetriever(dbContext),
            responseCache ?? new MemoryIdempotencyStore(),
            new OfflineAgentProvider(),
            new ProviderRequestBudgets([], TimeProvider.System, NullLoggerFactory.Instance),
            new TenantContext(),
            agentConfiguration,
            new AiResponseEvaluator(),
            [
                new IndividualInsightGenerator(),
                new SprintInsightGenerator(),
                new CompanyInsightGenerator()
            ],
            NullLogger<MicrosoftAgentService>.Instance);
    }

    /// <summary>No API key configured.</summary>
    private sealed class OfflineAgentProvider : IAgentProvider
    {
        public bool IsLiveInferenceAvailable => false;

        public IReadOnlyList<ProvisionedAgent> BuildAgentChain(
            string instructions,
            string agentName,
            IReadOnlyList<Microsoft.Extensions.AI.AITool>? tools = null) => [];
    }
}
