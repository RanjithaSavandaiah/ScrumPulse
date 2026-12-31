namespace ScrumPulse.Application.Services;

using ScrumPulse.Application.DTOs;

public interface IBoardConnectionService
{
    Task<BoardConnectionDto?> GetConnectionAsync(CancellationToken cancellationToken = default);

    /// <summary>A squad has one connection, so this creates or updates it.</summary>
    Task<BoardConnectionDto> SaveConnectionAsync(SaveBoardConnectionRequest request, CancellationToken cancellationToken = default);

    /// <returns>False when there was nothing to remove.</returns>
    Task<bool> DeleteConnectionAsync(CancellationToken cancellationToken = default);

    Task<BoardConnectionTestResult> TestConnectionAsync(CancellationToken cancellationToken = default);

    Task<BoardSyncResultDto> SyncAsync(bool fullResync = false, CancellationToken cancellationToken = default);

    // Works without a stored connection.
    Task<BoardSyncResultDto> ImportFromFileAsync(string csvContent, CancellationToken cancellationToken = default);
}
