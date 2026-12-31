namespace ScrumPulse.AI.Providers;

using Microsoft.Extensions.Logging;

/// <summary>
/// Counts requests per day, so we stop before the provider starts answering 429. Kept in memory: after a
/// restart the count starts again, and the first 429 pauses the provider.
/// </summary>
public sealed class DailyRequestBudget(int dailyLimit, TimeProvider timeProvider, ILogger<DailyRequestBudget> logger)
{
    private readonly Lock _gate = new();

    private DateOnly _currentDay = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
    private int _requestsToday;
    private DateTimeOffset? _quotaExhaustedUntil;

    /// <summary>False when today's requests are used up or the provider is paused.</summary>
    public bool TryReserve()
    {
        lock (_gate)
        {
            var now = timeProvider.GetUtcNow();
            RollOverDayIfNeeded(now);

            if (_quotaExhaustedUntil is { } exhaustedUntil && now < exhaustedUntil)
            {
                return false;
            }

            if (_requestsToday >= dailyLimit)
            {
                logger.LogWarning(
                    "Daily request allowance of {DailyLimit} for this provider is spent. Skipping it until UTC midnight.",
                    dailyLimit);

                return false;
            }

            _requestsToday++;
            return true;
        }
    }

    /// <summary>Pauses the provider, by default for fifteen minutes.</summary>
    public void RecordQuotaExhausted(TimeSpan? retryAfter = null)
    {
        lock (_gate)
        {
            var backoff = retryAfter ?? TimeSpan.FromMinutes(15);
            _quotaExhaustedUntil = timeProvider.GetUtcNow().Add(backoff);

            logger.LogWarning(
                "Provider reported quota exhaustion. Pausing calls to it for {BackoffMinutes} minutes.",
                backoff.TotalMinutes);
        }
    }

    public int RequestsUsedToday
    {
        get
        {
            lock (_gate)
            {
                RollOverDayIfNeeded(timeProvider.GetUtcNow());
                return _requestsToday;
            }
        }
    }

    private void RollOverDayIfNeeded(DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        if (today == _currentDay)
        {
            return;
        }

        _currentDay = today;
        _requestsToday = 0;
        _quotaExhaustedUntil = null;
    }
}
