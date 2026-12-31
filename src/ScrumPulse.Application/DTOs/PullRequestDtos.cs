namespace ScrumPulse.Application.DTOs;

using System.ComponentModel.DataAnnotations;
using ScrumPulse.Application.Common.Validation;

public record PullRequestLogDto(
    Guid Id,
    Guid? WorkItemId,
    string? WorkItemTitle,
    Guid AuthorId,
    string AuthorName,
    Guid? ReviewerId,
    string? ReviewerName,
    Guid? SprintId,
    string? SprintName,
    string PrNumber,
    string PrTitle,
    string PrUrl,
    int TotalCommentsCount,
    int ActionableCommentsCount,
    string ReviewSummary,
    string ReviewStatus,
    DateTime CreatedAtUtc,
    DateTime? MergedAtUtc
);

public record CreatePullRequestLogRequest(
    Guid? WorkItemId,
    Guid AuthorId,
    Guid? ReviewerId,
    Guid? SprintId,
    [StringLength(50)] string PrNumber,
    [StringLength(300)] string PrTitle,
    [StringLength(500)][WebLink] string PrUrl,
    int TotalCommentsCount,
    int ActionableCommentsCount,
    [StringLength(2000)] string ReviewSummary,
    [StringLength(50)] string ReviewStatus
);

public record DeveloperPrMetricsDto(
    Guid DeveloperId,
    string DeveloperName,
    string DeveloperRole,
    string DeveloperAvatar,
    int TotalPrsCreated,
    int TotalCommentsReceived,
    int ActionableCommentsReceived,
    double ActionabilityRatePercentage,
    double AvgCommentsPerPr,
    List<PullRequestLogDto> Prs
);

public record PullRequestSyncResultDto(
    int ImportedCount,
    int CreatedCount,
    int UpdatedCount,
    DateTime SyncedAtUtc,
    List<string> UnmatchedAuthors,
    List<string> Warnings
);

public record ImportPrCsvRequest(string CsvContent);

