namespace ScrumPulse.Application.Services;

using ScrumPulse.Application.DTOs;

public interface IPullRequestSyncService
{
    Task<PullRequestSyncResultDto> SyncFromAzureDevOpsAsync(CancellationToken cancellationToken = default);

    Task<PullRequestSyncResultDto> ImportFromCsvAsync(string csvContent, CancellationToken cancellationToken = default);
}
