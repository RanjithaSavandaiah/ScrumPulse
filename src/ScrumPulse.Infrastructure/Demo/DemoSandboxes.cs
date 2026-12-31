namespace ScrumPulse.Infrastructure.Demo;

using System.Collections.Concurrent;
using System.Security.Cryptography;

/// <summary>
/// All demos that are open. Kept in memory on purpose: a demo is worth nothing after a restart. With several instances
/// the load balancer has to send a visitor to the same one.
/// </summary>
public sealed class DemoSandboxes : IDisposable
{
    /// <summary>Long enough for a meeting with a break.</summary>
    public static readonly TimeSpan IdleTime = TimeSpan.FromHours(3);

    /// <summary>At most 4 MB each. The one that was not used for longest makes room for a new one.</summary>
    public const int MaximumCount = 30;

    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<string, Entry> _entries = new();
    private readonly ITimer _cleanup;

    // Filling a database takes the small server a moment, so not many at once.
    private readonly SemaphoreSlim _creating = new(2);

    public DemoSandboxes(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
        _cleanup = timeProvider.CreateTimer(_ => RemoveIdle(), null, TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(10));
    }

    public async Task<DemoSandbox> CreateAsync(CancellationToken cancellationToken = default)
    {
        await _creating.WaitAsync(cancellationToken);

        try
        {
            while (_entries.Count >= MaximumCount) Remove(_entries.MinBy(entry => entry.Value.LastUsed).Key);

            var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            var now = _timeProvider.GetUtcNow();
            var sandbox = await DemoSandbox.CreateAsync(id, now.UtcDateTime, cancellationToken);
            _entries[id] = new Entry(sandbox, now);

            return sandbox;
        }
        finally
        {
            _creating.Release();
        }
    }

    /// <summary>Null when there is none with this id, or when it was not used for too long.</summary>
    public DemoSandbox? Find(string id)
    {
        if (!_entries.TryGetValue(id, out var entry)) return null;

        var now = _timeProvider.GetUtcNow();
        if (now - entry.LastUsed > IdleTime)
        {
            Remove(id);
            return null;
        }

        _entries.TryUpdate(id, entry with { LastUsed = now }, entry);
        return entry.Sandbox;
    }

    public void Remove(string id)
    {
        if (_entries.TryRemove(id, out var entry)) entry.Sandbox.Dispose();
    }

    public void Dispose()
    {
        _cleanup.Dispose();
        _creating.Dispose();
        foreach (var id in _entries.Keys) Remove(id);
    }

    private void RemoveIdle()
    {
        var oldest = _timeProvider.GetUtcNow() - IdleTime;
        foreach (var (id, entry) in _entries)
        {
            if (entry.LastUsed < oldest) Remove(id);
        }
    }

    private sealed record Entry(DemoSandbox Sandbox, DateTimeOffset LastUsed);
}
