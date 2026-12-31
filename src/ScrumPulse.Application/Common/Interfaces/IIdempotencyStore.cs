namespace ScrumPulse.Application.Common.Interfaces;

public interface IIdempotencyStore
{
    Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default);
    Task<T?> GetResponseAsync<T>(string key, CancellationToken cancellationToken = default);
    Task SaveResponseAsync<T>(string key, T response, TimeSpan? expiry = null, CancellationToken cancellationToken = default);
}
