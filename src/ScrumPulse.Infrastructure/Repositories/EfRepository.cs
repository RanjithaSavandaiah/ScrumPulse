namespace ScrumPulse.Infrastructure.Repositories;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Specifications;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Domain.Common;
using ScrumPulse.Infrastructure.Persistence;

/// <summary>Lists are not tracked. Load a single entity to change it.</summary>
public class EfRepository<T>(AppDbContext dbContext) : IAsyncRepository<T> where T : BaseEntity
{
    private readonly DbSet<T> _dbSet = dbContext.Set<T>();

    public async Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await _dbSet.FirstOrDefaultAsync(entity => entity.Id == id, cancellationToken);

    public async Task<IReadOnlyList<T>> ListAsync(ISpecification<T> spec, CancellationToken cancellationToken = default) =>
        await ApplySpecification(spec).AsNoTracking().ToListAsync(cancellationToken);

    public async Task<T?> FirstOrDefaultAsync(ISpecification<T> spec, CancellationToken cancellationToken = default) =>
        await ApplySpecification(spec).FirstOrDefaultAsync(cancellationToken);

    public async Task<int> CountAsync(ISpecification<T>? spec = null, CancellationToken cancellationToken = default) =>
        spec != null ? await ApplySpecification(spec).CountAsync(cancellationToken) : await _dbSet.CountAsync(cancellationToken);

    public async Task<T> AddAsync(T entity, CancellationToken cancellationToken = default)
    {
        await _dbSet.AddAsync(entity, cancellationToken);
        return entity;
    }

    public Task DeleteAsync(T entity, CancellationToken cancellationToken = default)
    {
        _dbSet.Remove(entity);
        return Task.CompletedTask;
    }

    private IQueryable<T> ApplySpecification(ISpecification<T> spec)
    {
        var query = _dbSet.AsQueryable();

        if (spec.Criteria != null)
        {
            query = query.Where(spec.Criteria);
        }

        query = spec.Includes.Aggregate(query, (current, include) => current.Include(include));

        if (spec.OrderByDescending != null)
        {
            var ordered = query.OrderByDescending(spec.OrderByDescending);
            query = spec.ThenByDescending != null ? ordered.ThenByDescending(spec.ThenByDescending) : ordered;
        }

        if (spec.IsPagingEnabled)
        {
            query = query.Skip(spec.Skip).Take(spec.Take);
        }

        return query;
    }
}
