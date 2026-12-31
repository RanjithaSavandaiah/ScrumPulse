namespace ScrumPulse.Infrastructure.Repositories;

using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Domain.Common;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Services;

/// <summary>Saves the changes and publishes the domain events afterwards.</summary>
public class EfUnitOfWork(AppDbContext dbContext, DomainEventDispatcher eventDispatcher, ILogger<EfUnitOfWork> logger) : IUnitOfWork
{
    private readonly ConcurrentDictionary<Type, object> _repositories = new();
    private bool _disposed;

    public IAsyncRepository<T> Repository<T>() where T : BaseEntity
    {
        return (IAsyncRepository<T>)_repositories.GetOrAdd(typeof(T), _ => new EfRepository<T>(dbContext));
    }

    public async Task<int> CommitAsync(CancellationToken cancellationToken = default)
    {
        var entitiesWithEvents = dbContext.ChangeTracker.Entries<BaseEntity>()
            .Select(entry => entry.Entity)
            .Where(entity => entity.DomainEvents.Count > 0)
            .ToList();

        var events = entitiesWithEvents.SelectMany(entity => entity.DomainEvents).ToList();

        var result = await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogDebug("UnitOfWork committed {ChangeCount} changes, dispatching {EventCount} domain events",
            result, events.Count);

        foreach (var entity in entitiesWithEvents)
        {
            entity.ClearDomainEvents();
        }

        foreach (var domainEvent in events)
        {
            await eventDispatcher.DispatchAsync(domainEvent, cancellationToken);
        }

        return result;
    }

    public Task CommitWithRetryAsync<T>(T entity, Action<T> change, CancellationToken cancellationToken = default) where T : BaseEntity =>
        dbContext.SaveWithRetryAsync(entity, change, cancellationToken);

    /// <summary>The container disposes the DbContext.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _repositories.Clear();
    }
}
