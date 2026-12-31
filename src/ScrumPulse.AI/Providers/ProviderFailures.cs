namespace ScrumPulse.AI.Providers;

using Microsoft.Extensions.Logging;
using ScrumPulse.AI.Telemetry;

internal static class ProviderFailures
{
    /// <summary>A used-up limit is normal on a free plan. Anything else is a fault, such as a model that was switched off.</summary>
    public static void Report(ILogger logger, Exception exception, string feature, string providerName)
    {
        if (exception is ProviderOverLimitException)
        {
            logger.LogInformation("{Provider} is skipped for {Feature}: it has no requests left for now.", providerName, feature);
            AiTelemetry.RecordAnswer(feature, providerName, AnswerOutcome.OverLimit);
            return;
        }

        logger.LogError(exception, "{Provider} failed for {Feature}. The next one is tried.", providerName, feature);
        AiTelemetry.RecordAnswer(feature, providerName, AnswerOutcome.Failed);
    }
}
