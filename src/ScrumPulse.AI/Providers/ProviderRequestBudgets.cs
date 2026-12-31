namespace ScrumPulse.AI.Providers;

using Microsoft.Extensions.Logging;
using ScrumPulse.AI.Configuration;

/// <summary>One budget per provider, so one that ran out does not pause the others.</summary>
public sealed class ProviderRequestBudgets(
    IEnumerable<AiProviderOptions> providers,
    TimeProvider timeProvider,
    ILoggerFactory loggerFactory)
{
    private readonly ILogger<ProviderRequestBudgets> _logger = loggerFactory.CreateLogger<ProviderRequestBudgets>();

    // Configuration adds to the default list, so a name can occur twice. The last one counts.
    private readonly Dictionary<string, DailyRequestBudget> _budgets = providers
        .GroupBy(provider => provider.Name, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(
            sameName => sameName.Key,
            sameName => new DailyRequestBudget(
                sameName.Last().DailyRequestBudget,
                timeProvider,
                loggerFactory.CreateLogger<DailyRequestBudget>()),
            StringComparer.OrdinalIgnoreCase);

    /// <returns>False when that provider is spent, paused, or has no configured budget.</returns>
    public bool TryReserve(string providerName)
    {
        if (_budgets.TryGetValue(providerName, out var budget))
        {
            return budget.TryReserve();
        }

        _logger.LogWarning("No request budget is configured for provider {Provider}. Skipping it.", providerName);
        return false;
    }

    public void RecordQuotaExhausted(string providerName, TimeSpan? retryAfter = null)
    {
        if (_budgets.TryGetValue(providerName, out var budget))
        {
            budget.RecordQuotaExhausted(retryAfter);
        }
    }
}
