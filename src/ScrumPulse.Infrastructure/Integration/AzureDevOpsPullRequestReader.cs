namespace ScrumPulse.Infrastructure.Integration;

using Microsoft.Extensions.Logging;
using ScrumPulse.Application.Integration;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;

/// <summary>Reads the pull requests of one connection, with what reviewers wrote.</summary>
internal sealed class AzureDevOpsPullRequestReader(
    AzureDevOpsApi api,
    BoardConnection connection,
    IReadOnlyCollection<string> rosterIdentities,
    ILogger logger)
{
    // One request for each repository and each discussion, so both are capped.
    private const int MaxRepositories = 20;
    private const int PageSize = 100;
    private const int MaxPages = 10;
    private const int MaxThreadLookups = 30;

    private int threadLookupBudget = MaxThreadLookups;

    public async Task<IReadOnlyList<ImportedPullRequest>> ReadAsync(CancellationToken cancellationToken)
    {
        using var response = await api.GetAsync($"{api.ProjectUrl}/_apis/git/repositories", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning(
                "Azure DevOps Git repositories query returned {StatusCode} for project {Project}.",
                (int)response.StatusCode,
                connection.ProjectName);
            return [];
        }

        var payload = await AzureDevOpsApi.ReadAsync<GitRepositoriesResponse>(response, cancellationToken);
        List<ImportedPullRequest> imported = [];

        foreach (var repository in (payload?.Value ?? []).Take(MaxRepositories))
        {
            foreach (var pullRequest in await FetchPullRequestsAsync(repository.Id, cancellationToken))
            {
                if (IsWanted(pullRequest))
                {
                    var comments = await FetchCommentsAsync(repository.Id, pullRequest.PullRequestId, cancellationToken);
                    imported.Add(ToImportedPullRequest(pullRequest, comments));
                }
            }
        }

        return imported;
    }

    private async Task<IReadOnlyList<GitPullRequestItem>> FetchPullRequestsAsync(string repositoryId, CancellationToken cancellationToken)
    {
        List<GitPullRequestItem> pullRequests = [];

        for (var page = 0; page < MaxPages; page++)
        {
            using var response = await api.GetAsync(
                $"{api.ProjectUrl}/_apis/git/repositories/{repositoryId}/pullrequests?searchCriteria.status=all&$top={PageSize}&$skip={page * PageSize}",
                cancellationToken);

            if (!response.IsSuccessStatusCode) break;

            var found = (await AzureDevOpsApi.ReadAsync<GitPullRequestsResponse>(response, cancellationToken))?.Value ?? [];
            pullRequests.AddRange(found);

            if (found.Count < PageSize) break;
        }

        return pullRequests;
    }

    /// <summary>Comments of one pull request. When they cannot be read, the pull request is still imported.</summary>
    private async Task<List<ReviewComment>> FetchCommentsAsync(string repositoryId, int pullRequestId, CancellationToken cancellationToken)
    {
        if (threadLookupBudget-- <= 0)
        {
            return [];
        }

        try
        {
            using var response = await api.GetAsync(
                $"{api.ProjectUrl}/_apis/git/repositories/{repositoryId}/pullrequests/{pullRequestId}/threads",
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return [];
            }

            var payload = await AzureDevOpsApi.ReadAsync<GitThreadsResponse>(response, cancellationToken);

            return [.. (payload?.Value ?? [])
                .SelectMany(thread => thread.Comments ?? [])
                .Where(comment => !string.IsNullOrWhiteSpace(comment.Content) && comment.CommentType != "system")
                .Select(comment => new ReviewComment(
                    pullRequestId,
                    comment.Content!,
                    rosterIdentities.Count == 0 || IsOnRoster(comment.Author)))];
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Failed to fetch review threads for PR #{PrId}", pullRequestId);
            return [];
        }
    }

    private bool IsWanted(GitPullRequestItem pullRequest) =>
        connection.AssigneeFilter != BoardAssigneeFilter.RosterMembersOnly ||
        rosterIdentities.Count == 0 ||
        IsOnRoster(pullRequest.CreatedBy);

    private bool IsOnRoster(GitIdentity? person) =>
        person is not null && rosterIdentities.Any(identity =>
            !string.IsNullOrWhiteSpace(identity) &&
            (identity.Equals(person.UniqueName, StringComparison.OrdinalIgnoreCase) ||
             identity.Equals(person.DisplayName, StringComparison.OrdinalIgnoreCase)));

    private static ImportedPullRequest ToImportedPullRequest(GitPullRequestItem pullRequest, List<ReviewComment> comments)
    {
        var report = ReviewCommentAnalyser.Analyse(comments);
        var reviewer = pullRequest.Reviewers?.FirstOrDefault();

        return new ImportedPullRequest(
            ExternalPrId: pullRequest.PullRequestId.ToString(),
            PrNumber: $"#{pullRequest.PullRequestId}",
            Title: pullRequest.Title ?? $"Pull Request #{pullRequest.PullRequestId}",
            Url: pullRequest.Url ?? string.Empty,
            AuthorIdentity: pullRequest.CreatedBy?.UniqueName,
            AuthorDisplayName: pullRequest.CreatedBy?.DisplayName,
            ReviewerIdentity: reviewer?.UniqueName,
            ReviewerDisplayName: reviewer?.DisplayName,
            CreatedAtUtc: pullRequest.CreationDate.ToUniversalTime(),
            ClosedAtUtc: pullRequest.ClosedDate?.ToUniversalTime(),
            Status: pullRequest.Status ?? "active",
            TotalCommentsCount: report.TotalComments,
            ActionableCommentsCount: report.ActionableComments,
            ReviewSummary: Summarise(report),
            Comments: comments);
    }

    private static string Summarise(ReviewInsightReport report)
    {
        if (report.CoachingSignals.Count > 0)
        {
            return string.Join("; ", report.CoachingSignals);
        }

        return report.Themes.Count > 0
            ? $"Themes: {string.Join(", ", report.Themes.Select(theme => theme.Theme))}"
            : "No review comments recorded";
    }
}
