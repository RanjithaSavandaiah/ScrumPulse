namespace ScrumPulse.AI.Retrieval;

using ScrumPulse.AI.Strategies;

/// <summary>Reads the figures for insights and chat, so both show the same numbers.</summary>
public interface IDeliveryMetricsRetriever
{
    Task<InsightContext> BuildMemberContextAsync(Guid memberId, CancellationToken cancellationToken = default);

    Task<InsightContext> BuildSprintContextAsync(Guid sprintId, CancellationToken cancellationToken = default);

    Task<InsightContext> BuildPortfolioContextAsync(CancellationToken cancellationToken = default);

    /// <summary>Null when no sprint is active.</summary>
    Task<InsightContext?> BuildActiveSprintContextAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BlockerSummary>> GetOpenBlockersAsync(int maximumResults, CancellationToken cancellationToken = default);

    /// <summary>Used to remove names from text that leaves the application.</summary>
    Task<IReadOnlyList<string>> GetMemberNamesAsync(CancellationToken cancellationToken = default);
}

/// <summary>An open blocker. The SLA is eight hours.</summary>
public readonly record struct BlockerSummary(string Category, double HoursWaiting, bool BreachesSla);
