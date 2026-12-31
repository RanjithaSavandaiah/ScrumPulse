namespace ScrumPulse.AI;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ScrumPulse.AI.Configuration;
using ScrumPulse.AI.Demo;
using ScrumPulse.AI.Evaluation;
using ScrumPulse.AI.Orchestration;
using ScrumPulse.AI.Providers;
using ScrumPulse.AI.Retrieval;
using ScrumPulse.AI.Services;
using ScrumPulse.AI.Strategies;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.Services;

public static class DependencyInjection
{
    public static IServiceCollection AddAiServices(this IServiceCollection services, IConfiguration configuration)
    {
        var agentConfiguration = new AgentConfiguration();
        configuration.GetSection("AgentConfiguration").Bind(agentConfiguration);
        services.AddSingleton(agentConfiguration);

        // Singletons, because they hold connections and the request counts of today.
        services.AddSingleton<AgentFactory>();
        services.AddSingleton<OpenAiCompatibleAgentProvider>();
        services.AddSingleton<DemoAgentProvider>();
        services.AddScoped<IAgentProvider>(serviceProvider => IsDemo(serviceProvider)
            ? serviceProvider.GetRequiredService<DemoAgentProvider>()
            : serviceProvider.GetRequiredService<OpenAiCompatibleAgentProvider>());

        services.AddSingleton(serviceProvider => new ProviderRequestBudgets(
            agentConfiguration.Providers,
            TimeProvider.System,
            serviceProvider.GetRequiredService<ILoggerFactory>()));

        services.AddSingleton<AiResponseEvaluator>();

        // Scoped, so it reads with the squad filter of the request.
        services.AddScoped<IDeliveryMetricsRetriever, DeliveryMetricsRetriever>();

        services.AddSingleton<IInsightGenerator, IndividualInsightGenerator>();
        services.AddSingleton<IInsightGenerator, SprintInsightGenerator>();
        services.AddSingleton<IInsightGenerator, CompanyInsightGenerator>();

        services.AddSingleton<RuleBasedAnalysis>();
        services.AddScoped<InsightWorkflow>();

        services.AddScoped<DeliveryAssistant>();
        services.AddScoped<IAiAgentService, MicrosoftAgentService>();

        services.AddScoped<StandupTranscriptService>();
        services.AddScoped<DemoTranscriptService>();
        services.AddScoped<IStandupTranscriptService>(serviceProvider => IsDemo(serviceProvider)
            ? serviceProvider.GetRequiredService<DemoTranscriptService>()
            : serviceProvider.GetRequiredService<StandupTranscriptService>());

        // Whisper needs a while for thirty seconds of audio.
        services
            .AddHttpClient<GroqWhisperTranscriptionService>(
                GroqWhisperTranscriptionService.HttpClientName,
                httpClient => httpClient.Timeout = TimeSpan.FromSeconds(90));
        services.AddTransient<IAudioTranscriptionService>(serviceProvider => IsDemo(serviceProvider)
            ? new NoTranscription()
            : serviceProvider.GetRequiredService<GroqWhisperTranscriptionService>());

        return services;
    }

    private static bool IsDemo(IServiceProvider serviceProvider) => serviceProvider.GetRequiredService<IDemoContext>().IsActive;
}
