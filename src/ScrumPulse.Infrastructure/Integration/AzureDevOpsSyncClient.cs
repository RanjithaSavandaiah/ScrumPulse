namespace ScrumPulse.Infrastructure.Integration;

using System.Net;
using Microsoft.Extensions.Logging;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.Integration;
using ScrumPulse.Domain.Entities;

/// <summary>Reads work items and pull requests from the Azure DevOps project a squad has connected.</summary>
public sealed class AzureDevOpsSyncClient(
    HttpClient httpClient,
    ICredentialProtector credentialProtector,
    ILogger<AzureDevOpsSyncClient> logger) : IBoardSyncClient
{
    /// <inheritdoc />
    public async Task<string?> TestConnectionAsync(BoardConnection connection, CancellationToken cancellationToken = default)
    {
        if (OpenApi(connection) is not { } api)
        {
            return "No access token is stored for this board. Enter a personal access token and save.";
        }

        try
        {
            // Any request will do to test the token.
            using var response = await api.GetAsync($"{api.OrganizationUrl}/_apis/projects", cancellationToken);

            return response.StatusCode switch
            {
                HttpStatusCode.OK => null,
                HttpStatusCode.Unauthorized or HttpStatusCode.NonAuthoritativeInformation =>
                    "Azure DevOps rejected the token. Check it has not expired and grants Work Items (Read).",
                HttpStatusCode.Forbidden =>
                    "The token is valid but lacks permission to read this organisation.",
                HttpStatusCode.NotFound =>
                    "That organisation URL was not found. It should look like https://dev.azure.com/your-org.",
                _ => $"Azure DevOps returned {(int)response.StatusCode} when testing the connection."
            };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Azure DevOps connection test failed.");
            return "Could not reach Azure DevOps. Check the organisation URL and your network.";
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ImportedWorkItem>> FetchWorkItemsAsync(
        BoardConnection connection,
        IReadOnlyCollection<string> rosterIdentities,
        DateTime? changedSince,
        CancellationToken cancellationToken = default)
    {
        if (OpenApi(connection) is not { } api)
        {
            return [];
        }

        var imported = await new AzureDevOpsWorkItemReader(api, connection, logger).ReadAsync(rosterIdentities, changedSince, cancellationToken);

        logger.LogInformation(
            "Azure DevOps sync fetched {ItemCount} work item(s) for project {Project}",
            imported.Count,
            connection.ProjectName);

        return imported;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ImportedPullRequest>> FetchPullRequestsAsync(
        BoardConnection connection,
        IReadOnlyCollection<string> rosterIdentities,
        CancellationToken cancellationToken = default)
    {
        if (OpenApi(connection) is not { } api)
        {
            return [];
        }

        var imported = await new AzureDevOpsPullRequestReader(api, connection, rosterIdentities, logger).ReadAsync(cancellationToken);

        logger.LogInformation(
            "Azure DevOps sync fetched {Count} pull request(s) for project {Project}",
            imported.Count,
            connection.ProjectName);

        return imported;
    }

    private AzureDevOpsApi? OpenApi(BoardConnection connection) =>
        !string.IsNullOrWhiteSpace(connection.EncryptedCredential) &&
        credentialProtector.Unprotect(connection.EncryptedCredential) is { } token
            ? new AzureDevOpsApi(httpClient, connection, token)
            : null;
}
