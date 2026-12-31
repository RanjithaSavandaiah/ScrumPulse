namespace ScrumPulse.Infrastructure.Services;

using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ScrumPulse.Application.Common.Interfaces;

/// <summary>Remembers responses in memory. The oldest go first when it is full.</summary>
public sealed class MemoryIdempotencyStore : IIdempotencyStore, IDisposable
{
    private sealed record CacheItem(string SerializedData, DateTime ExpiryUtc);

    private readonly ConcurrentDictionary<string, CacheItem> _cache = new();
    private const int MaxCapacity = 10_000;

    public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue(key, out var item))
        {
            if (item.ExpiryUtc > DateTime.UtcNow) return Task.FromResult(true);
            _cache.TryRemove(key, out _);
        }
        return Task.FromResult(false);
    }

    public Task<T?> GetResponseAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue(key, out var item))
        {
            if (item.ExpiryUtc > DateTime.UtcNow)
            {
                return Task.FromResult(JsonSerializer.Deserialize<T>(item.SerializedData));
            }
            _cache.TryRemove(key, out _);
        }
        return Task.FromResult<T?>(default);
    }

    public Task SaveResponseAsync<T>(string key, T response, TimeSpan? expiry = null, CancellationToken cancellationToken = default)
    {
        if (_cache.Count >= MaxCapacity)
        {
            EvictExpiredEntries();
        }

        if (_cache.Count >= MaxCapacity)
        {
            var oldestKeys = _cache
                .OrderBy(entry => entry.Value.ExpiryUtc)
                .Take(_cache.Count - MaxCapacity + 1)
                .Select(entry => entry.Key)
                .ToList();

            foreach (var oldKey in oldestKeys)
            {
                _cache.TryRemove(oldKey, out _);
            }
        }

        var duration = expiry ?? TimeSpan.FromHours(1);
        var json = JsonSerializer.Serialize(response);
        _cache[key] = new CacheItem(json, DateTime.UtcNow.Add(duration));
        return Task.CompletedTask;
    }

    internal int EvictExpiredEntries()
    {
        var now = DateTime.UtcNow;
        var expiredKeys = _cache
            .Where(entry => entry.Value.ExpiryUtc <= now)
            .Select(entry => entry.Key)
            .ToList();

        foreach (var key in expiredKeys)
        {
            _cache.TryRemove(key, out _);
        }
        return expiredKeys.Count;
    }

    public int Count => _cache.Count;

    public void Dispose()
    {
        _cache.Clear();
    }
}

/// <summary>Removes expired entries regularly.</summary>
public sealed class IdempotencyCleanupService(IIdempotencyStore store, ILogger<IdempotencyCleanupService> logger) : BackgroundService
{
    private readonly MemoryIdempotencyStore _store = (MemoryIdempotencyStore)store;

    public TimeSpan Interval { get; init; } = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                var evicted = _store.EvictExpiredEntries();
                logger.LogDebug("Removed {Count} expired idempotency entries, {Remaining} remain", evicted, _store.Count);
            }
        }
        catch (OperationCanceledException)
        {
            // The application is stopping.
        }
    }
}
