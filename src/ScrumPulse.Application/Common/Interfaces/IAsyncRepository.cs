namespace ScrumPulse.Application.Common.Interfaces;

using ScrumPulse.Application.Specifications;
using ScrumPulse.Domain.Common;

public interface IAsyncRepository<T> where T : BaseEntity
{
    Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<T>> ListAsync(ISpecification<T> spec, CancellationToken cancellationToken = default);
    Task<T?> FirstOrDefaultAsync(ISpecification<T> spec, CancellationToken cancellationToken = default);
    Task<int> CountAsync(ISpecification<T>? spec = null, CancellationToken cancellationToken = default);
    Task<T> AddAsync(T entity, CancellationToken cancellationToken = default);
    Task DeleteAsync(T entity, CancellationToken cancellationToken = default);
}

public interface IUnitOfWork : IDisposable
{
    IAsyncRepository<T> Repository<T>() where T : BaseEntity;
    Task<int> CommitAsync(CancellationToken cancellationToken = default);

    /// <inheritdoc cref="IAppDbContext.SaveWithRetryAsync{T}" />
    Task CommitWithRetryAsync<T>(T entity, Action<T> change, CancellationToken cancellationToken = default) where T : BaseEntity;
}
