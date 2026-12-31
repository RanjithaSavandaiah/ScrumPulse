namespace ScrumPulse.Application.DTOs;

using ScrumPulse.Domain.Enums;

/// <param name="RunningSprint">Counted up to today, so its figures still change.</param>
/// <param name="CarriedOver">Items closed at the end of a sprint and created again in the next. Counted once.</param>
public record DeveloperReportDto(
    string SquadName,
    IReadOnlyList<ReportSprintDto> Sprints,
    string? RunningSprint,
    DateTime FirstDay,
    DateTime LastDay,
    SquadResultsDto Squad,
    IReadOnlyList<DeveloperFiguresDto> Developers,
    int CarriedOver,
    int WithoutEstimate,
    DateTime? LastSyncedAtUtc,
    DateTime GeneratedAtUtc);

/// <summary>For management and clients. Has no names.</summary>
/// <param name="Overall">Of the sprints that have ended, or of the running one when there is no other.</param>
/// <param name="Earlier">Of the first half of those sprints, to compare with <paramref name="Later"/>. Null with fewer than two.</param>
/// <param name="Later">Of just as many sprints at the end.</param>
public record SquadResultsDto(
    SquadFiguresDto Overall,
    SquadFiguresDto? Earlier,
    SquadFiguresDto? Later,
    IReadOnlyList<SprintResultDto> Sprints,
    IReadOnlyList<DeliveredItemDto> Delivered);

/// <param name="DeliveredPercent">Of the commitment. Null when no sprint had one.</param>
/// <param name="LeadTimeDays">From the moment something was asked for until it was done. The median, like the cycle time.</param>
public record SquadFiguresDto(
    double? DeliveredPercent,
    int DeliveredPoints,
    int StoriesDelivered,
    int BugsFixed,
    int BugsFromProduction,
    double? LeadTimeDays,
    double? CycleTimeHours,
    double? ReviewWaitHours,
    int BlockersInTime,
    int BlockersTotal);

public record SprintResultDto(string Name, string Goal, int CommittedPoints, int DeliveredPoints, int StoriesDelivered, int BugsFixed);

public record DeliveredItemDto(string Key, string Title, WorkItemType Type, string Sprint, DateTime? CompletedAtUtc);

public record ReportSprintDto(Guid Id, string Name, DateTime StartDate, DateTime EndDate);

/// <param name="Position">Null for somebody who was there for less than half of the sprints.</param>
public record DeveloperFiguresDto(
    Guid MemberId,
    string Name,
    int? Position,
    MeasureDto Finished,
    MeasureDto EstimatedHours,
    MeasureDto PullRequestsRaised,
    MeasureDto PullRequestsMerged,
    DeveloperContextDto Context,
    ItemStatesDto Stories,
    ItemStatesDto Bugs,
    IReadOnlyList<int> FinishedPerSprint,
    IReadOnlyList<ReportItemDto> Items);

/// <param name="Position">1 is the highest. The same value gives the same position.</param>
public record MeasureDto(double Value, int? Position);

public record DeveloperContextDto(
    int SprintsActive,
    double CapacityHours,
    double LeaveDays,
    int StoriesAndBugsFinished,
    int NeededBugfix,
    int PullRequestsOpen,
    int PullRequestsAbandoned,
    int ReviewsGiven,
    double? ReviewWaitHours,
    double? CycleTimeHours,
    int KudosReceived);

public record ItemStatesDto(int Total, int Done, int Testing, int InProgress, int NotStarted, int Removed);

/// <param name="CarriedInto">The item it was created again as. Such an item is not counted.</param>
public record ReportItemDto(
    string Key,
    string Title,
    WorkItemType Type,
    string Sprint,
    double? EstimatedHours,
    DateTime? CompletedAtUtc,
    string? ParentKey,
    string? CarriedInto);
