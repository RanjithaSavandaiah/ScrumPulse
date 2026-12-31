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

    /// <summary>The sample data says things like "three hours ago", which must stay about right.</summary>
    public static readonly TimeSpan SpareTime = TimeSpan.FromHours(1);

    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<string, Entry> _entries = new();
    private readonly ITimer _cleanup;

    private readonly Lock _lock = new();
    private Spare? _next;

    public DemoSandboxes(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
        _cleanup = timeProvider.CreateTimer(_ => CleanUp(), null, TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(10));
    }

    /// <summary>
    /// Builds a demo for the next visitor. That takes the small server seconds, and longest for the first one after a
    /// start, so nobody should have to wait for it. One at a time, because it needs the whole processor.
    /// </summary>
    public Task PrepareAsync() => PrepareNext().Creation;

    public async Task<DemoSandbox> CreateAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            var next = PrepareNext();
            var sandbox = await next.Creation.WaitAsync(cancellationToken);

            lock (_lock)
            {
                // Somebody else who was waiting for it was faster.
                if (_next != next) continue;
                _next = null;
            }

            while (_entries.Count >= MaximumCount) Remove(_entries.MinBy(entry => entry.Value.LastUsed).Key);
            _entries[sandbox.Id] = new Entry(sandbox, _timeProvider.GetUtcNow());
            PrepareNext();

            return sandbox;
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
        foreach (var id in _entries.Keys) Remove(id);

        lock (_lock)
        {
            if (_next is not null) Discard(_next);
            _next = null;
        }
    }

    private Spare PrepareNext()
    {
        lock (_lock)
        {
            var now = _timeProvider.GetUtcNow();
            var isUsable = _next is { Creation.IsFaulted: false } && _next.Now.Date == now.Date && now - _next.Now < SpareTime;
            if (isUsable) return _next!;

            if (_next is not null) Discard(_next);
            var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            return _next = new Spare(Task.Run(() => DemoSandbox.CreateAsync(id, now.UtcDateTime, CancellationToken.None)), now);
        }
    }

    private static void Discard(Spare spare) => spare.Creation.ContinueWith(
        creation => creation.Result.Dispose(),
        CancellationToken.None,
        TaskContinuationOptions.OnlyOnRanToCompletion,
        TaskScheduler.Default);

    private void CleanUp()
    {
        PrepareNext();

        var oldest = _timeProvider.GetUtcNow() - IdleTime;
        foreach (var (id, entry) in _entries)
        {
            if (entry.LastUsed < oldest) Remove(id);
        }
    }

    private sealed record Entry(DemoSandbox Sandbox, DateTimeOffset LastUsed);

    /// <summary>A demo nobody has yet, and the time its data was made for.</summary>
    private sealed record Spare(Task<DemoSandbox> Creation, DateTimeOffset Now);
}
