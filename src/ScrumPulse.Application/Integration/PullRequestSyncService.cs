namespace ScrumPulse.Application.Integration;

using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.Common.Validation;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Services;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;

public sealed partial class PullRequestSyncService(
    IAppDbContext dbContext,
    IBoardSyncClient boardSyncClient,
    TimeProvider timeProvider,
    ILogger<PullRequestSyncService> logger) : IPullRequestSyncService
{
    public async Task<PullRequestSyncResultDto> SyncFromAzureDevOpsAsync(CancellationToken cancellationToken = default)
    {
        var connection = await FindConnectionAsync(cancellationToken)
            ?? throw new InvalidOperationException("No board connection is configured for this squad.");

        if (!connection.IsEnabled)
        {
            return new PullRequestSyncResultDto(0, 0, 0, timeProvider.GetUtcNow().UtcDateTime, [],
                ["The board connection is turned off. Enable it to sync."]);
        }

        if (!connection.HasStoredCredential)
        {
            return new PullRequestSyncResultDto(0, 0, 0, timeProvider.GetUtcNow().UtcDateTime, [],
                ["No access token is stored. Configure a personal access token in board settings."]);
        }

        var rosterMembers = await dbContext.TeamMembers.AsNoTracking().ToListAsync(cancellationToken);
        var rosterIdentities = rosterMembers
            .Select(member => member.Email)
            .Where(email => !string.IsNullOrWhiteSpace(email))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var sprints = await dbContext.Sprints.AsNoTracking().ToListAsync(cancellationToken);

        IReadOnlyList<ImportedPullRequest> importedPrs;
        try
        {
            importedPrs = await boardSyncClient.FetchPullRequestsAsync(connection, rosterIdentities, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Failed to fetch pull requests from Azure DevOps.");
            return new PullRequestSyncResultDto(0, 0, 0, timeProvider.GetUtcNow().UtcDateTime, [],
                ["Could not reach Azure DevOps Git service or read pull requests. Check your credentials and permissions."]);
        }

        // One query, there can be hundreds.
        var knownPullRequests = await dbContext.PullRequestReviewLogs.ToListAsync(cancellationToken);

        var createdCount = 0;
        var updatedCount = 0;
        List<string> unmatchedAuthors = [];
        List<string> warnings = [];

        foreach (var pullRequest in importedPrs)
        {
            var author = FindMember(pullRequest.AuthorIdentity, pullRequest.AuthorDisplayName, rosterMembers);
            if (author is null)
            {
                var label = !string.IsNullOrWhiteSpace(pullRequest.AuthorDisplayName)
                    ? pullRequest.AuthorDisplayName
                    : (pullRequest.AuthorIdentity ?? "Unknown Developer");
                unmatchedAuthors.Add(label);
                continue;
            }

            var reviewer = FindMember(pullRequest.ReviewerIdentity, pullRequest.ReviewerDisplayName, rosterMembers);
            var sprint = sprints.FirstOrDefault(candidate => candidate.StartDate.Date <= pullRequest.CreatedAtUtc && pullRequest.CreatedAtUtc < candidate.EndDate.Date.AddDays(1));

            var reviewStatus = MapStatus(pullRequest.Status);
            var (title, url) = ApplyPolicy(connection.ContentPolicy, pullRequest.PrNumber, pullRequest.Title, pullRequest.Url);

            var existing = knownPullRequests.FirstOrDefault(known => known.PrNumber == pullRequest.PrNumber || (!string.IsNullOrEmpty(pullRequest.Url) && known.PrUrl == pullRequest.Url));

            if (existing != null)
            {
                existing.PrTitle = title;
                existing.PrUrl = url;
                existing.TotalCommentsCount = pullRequest.TotalCommentsCount;
                existing.ActionableCommentsCount = pullRequest.ActionableCommentsCount;
                existing.ReviewSummary = pullRequest.ReviewSummary;
                existing.ReviewStatus = reviewStatus;
                if (reviewer != null) existing.ReviewerId = reviewer.Id;
                existing.SprintId = sprint?.Id ?? existing.SprintId;
                if (reviewStatus == ReviewStatusType.Merged)
                {
                    existing.MergedAtUtc = pullRequest.ClosedAtUtc ?? timeProvider.GetUtcNow().UtcDateTime;
                }
                updatedCount++;
            }
            else
            {
                var newLog = new PullRequestReviewLog
                {
                    CreatedAtUtc = pullRequest.CreatedAtUtc,
                    AuthorId = author.Id,
                    ReviewerId = reviewer?.Id,
                    SprintId = sprint?.Id,
                    PrNumber = pullRequest.PrNumber,
                    PrTitle = title,
                    PrUrl = url,
                    TotalCommentsCount = pullRequest.TotalCommentsCount,
                    ActionableCommentsCount = pullRequest.ActionableCommentsCount,
                    ReviewSummary = pullRequest.ReviewSummary,
                    ReviewStatus = reviewStatus,
                    MergedAtUtc = reviewStatus == ReviewStatusType.Merged
                        ? (pullRequest.ClosedAtUtc ?? timeProvider.GetUtcNow().UtcDateTime)
                        : null
                };
                dbContext.PullRequestReviewLogs.Add(newLog);
                createdCount++;
            }
        }

        if (unmatchedAuthors.Count > 0)
        {
            warnings.Add($"{unmatchedAuthors.Distinct().Count()} author(s) not found on squad roster were skipped.");
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Azure DevOps PR sync complete: {Imported} total, {Created} created, {Updated} updated",
            createdCount + updatedCount,
            createdCount,
            updatedCount);

        return new PullRequestSyncResultDto(
            createdCount + updatedCount,
            createdCount,
            updatedCount,
            timeProvider.GetUtcNow().UtcDateTime,
            [.. unmatchedAuthors.Distinct()],
            warnings);
    }

    public async Task<PullRequestSyncResultDto> ImportFromCsvAsync(string csvContent, CancellationToken cancellationToken = default)
    {
        var parseResult = PullRequestExportParser.Parse(csvContent);
        if (parseResult.Items.Count == 0)
        {
            return new PullRequestSyncResultDto(0, 0, 0, timeProvider.GetUtcNow().UtcDateTime, [], [.. parseResult.Warnings]);
        }

        var rosterMembers = await dbContext.TeamMembers.AsNoTracking().ToListAsync(cancellationToken);
        var sprints = await dbContext.Sprints.AsNoTracking().ToListAsync(cancellationToken);
        var contentPolicy = (await FindConnectionAsync(cancellationToken))?.ContentPolicy ?? ContentSensitivityPolicy.MetricsOnly;

        var createdCount = 0;
        var updatedCount = 0;
        List<string> unmatchedAuthors = [];
        List<string> warnings = [.. parseResult.Warnings];

        foreach (var item in parseResult.Items)
        {
            var author = FindMember(item.Author, item.Author, rosterMembers);
            if (author is null)
            {
                unmatchedAuthors.Add(item.Author);
                continue;
            }

            var reviewer = !string.IsNullOrWhiteSpace(item.Reviewer)
                ? FindMember(item.Reviewer, item.Reviewer, rosterMembers)
                : null;

            Sprint? sprint = null;
            if (!string.IsNullOrWhiteSpace(item.Sprint))
            {
                sprint = sprints.FirstOrDefault(candidate => candidate.Name.Equals(item.Sprint, StringComparison.OrdinalIgnoreCase));
            }
            if (sprint == null && item.CreatedAtUtc.HasValue)
            {
                sprint = sprints.FirstOrDefault(candidate => candidate.StartDate <= item.CreatedAtUtc && item.CreatedAtUtc <= candidate.EndDate.AddDays(1));
            }
            sprint ??= sprints.FirstOrDefault(candidate => candidate.IsActive);

            var reviewStatus = MapStatus(item.ReviewStatus);
            var (title, url) = ApplyPolicy(contentPolicy, item.PrNumber, item.Title, item.PrUrl);
            var summary = KeepsText(contentPolicy) ? SensitiveContentRedactor.Redact(item.ReviewSummary) ?? string.Empty : string.Empty;

            var existing = await dbContext.PullRequestReviewLogs
                .FirstOrDefaultAsync(pullRequest => pullRequest.PrNumber == item.PrNumber || (!string.IsNullOrEmpty(item.PrUrl) && pullRequest.PrUrl == item.PrUrl), cancellationToken);

            if (existing != null)
            {
                existing.PrTitle = title;
                existing.PrUrl = url;
                existing.TotalCommentsCount = item.TotalCommentsCount;
                existing.ActionableCommentsCount = item.ActionableCommentsCount;
                existing.ReviewSummary = summary;
                existing.ReviewStatus = reviewStatus;
                if (reviewer != null) existing.ReviewerId = reviewer.Id;
                if (sprint != null && !existing.SprintId.HasValue) existing.SprintId = sprint.Id;
                if (reviewStatus == ReviewStatusType.Merged && !existing.MergedAtUtc.HasValue)
                {
                    existing.MergedAtUtc = item.CreatedAtUtc ?? timeProvider.GetUtcNow().UtcDateTime;
                }
                updatedCount++;
            }
            else
            {
                var newLog = new PullRequestReviewLog
                {
                    CreatedAtUtc = item.CreatedAtUtc ?? timeProvider.GetUtcNow().UtcDateTime,
                    AuthorId = author.Id,
                    ReviewerId = reviewer?.Id,
                    SprintId = sprint?.Id,
                    PrNumber = item.PrNumber,
                    PrTitle = title,
                    PrUrl = url,
                    TotalCommentsCount = item.TotalCommentsCount,
                    ActionableCommentsCount = item.ActionableCommentsCount,
                    ReviewSummary = summary,
                    ReviewStatus = reviewStatus,
                    MergedAtUtc = reviewStatus == ReviewStatusType.Merged
                        ? (item.CreatedAtUtc ?? timeProvider.GetUtcNow().UtcDateTime)
                        : null
                };
                dbContext.PullRequestReviewLogs.Add(newLog);
                createdCount++;
            }
        }

        if (unmatchedAuthors.Count > 0)
        {
            warnings.Add($"{unmatchedAuthors.Distinct().Count()} author(s) not found on squad roster were skipped.");
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Pull request CSV import complete: {Imported} total, {Created} created, {Updated} updated",
            createdCount + updatedCount,
            createdCount,
            updatedCount);

        return new PullRequestSyncResultDto(
            createdCount + updatedCount,
            createdCount,
            updatedCount,
            timeProvider.GetUtcNow().UtcDateTime,
            [.. unmatchedAuthors.Distinct()],
            warnings);
    }

    private async Task<BoardConnection?> FindConnectionAsync(CancellationToken cancellationToken)
    {
        var connections = await dbContext.BoardConnections.ToListAsync(cancellationToken);

        return connections
            .OrderByDescending(connection => !string.IsNullOrEmpty(connection.EncryptedCredential))
            .ThenByDescending(connection => connection.UpdatedAtUtc ?? connection.CreatedAtUtc)
            .FirstOrDefault();
    }

    /// <summary>Links contain the names of the organisation, the project and the repository.</summary>
    private static (string Title, string Url) ApplyPolicy(ContentSensitivityPolicy policy, string number, string title, string url)
    {
        var neutralTitle = $"Pull request {number}";

        return KeepsText(policy)
            ? (SensitiveContentRedactor.Redact(title) ?? neutralTitle, WebLinkAttribute.IsWebLink(url) ? url : string.Empty)
            : (neutralTitle, string.Empty);
    }

    // Unknown policies are treated as the strictest one.
    private static bool KeepsText(ContentSensitivityPolicy policy) =>
        policy is ContentSensitivityPolicy.RedactedTitles or ContentSensitivityPolicy.RedactedTitlesAndDescriptions;

    [GeneratedRegex(@"^(\p{L}\.)+\d*$")]
    private static partial Regex InitialsPattern();

    private static TeamMember? FindMember(string? identity, string? displayName, IReadOnlyList<TeamMember> rosterMembers)
    {
        if (string.IsNullOrWhiteSpace(identity) && string.IsNullOrWhiteSpace(displayName))
        {
            return null;
        }

        // A masked file has initials for people outside the squad, and "E." is part of many names.
        if (displayName is not null && identity == displayName && InitialsPattern().IsMatch(displayName))
        {
            return rosterMembers.FirstOrDefault(member => member.Name.Equals(displayName, StringComparison.OrdinalIgnoreCase));
        }

        return rosterMembers.FirstOrDefault(member =>
            (!string.IsNullOrWhiteSpace(identity) && !string.IsNullOrWhiteSpace(member.Email) && member.Email.Equals(identity, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrWhiteSpace(displayName) && !string.IsNullOrWhiteSpace(member.Email) && member.Email.Equals(displayName, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrWhiteSpace(displayName) && member.Name.Equals(displayName, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrWhiteSpace(identity) && member.Name.Equals(identity, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrWhiteSpace(displayName) && member.Name.Contains(displayName, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrWhiteSpace(displayName) && displayName.Contains(member.Name, StringComparison.OrdinalIgnoreCase)));
    }

    private static ReviewStatusType MapStatus(string status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return ReviewStatusType.Approved;
        }

        return status.Trim().ToLowerInvariant() switch
        {
            "completed" or "merged" => ReviewStatusType.Merged,
            "abandoned" or "closed" => ReviewStatusType.Closed,
            "changesrequested" or "changes requested" or "rejected" => ReviewStatusType.ChangesRequested,
            _ => ReviewStatusType.Approved
        };
    }
}
