namespace ScrumPulse.Application.Mapping;

using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using System.Text.Json;

public static class MappingExtensions
{
    extension(WorkItem item)
    {
        public WorkItemDto ToDto() => new(
            item.Id, item.Key, item.Title, item.Description,
            item.Type, item.Status, item.Priority, item.StoryPoints,
            item.AssigneeId, item.Assignee?.Name, item.SprintId,
            item.PrNumber, item.PrUrl, item.PrBranch, item.TargetBranch,
            item.PrReviewerId, item.PrReviewer?.Name,
            item.CreatedAtUtc, item.PickedUpAtUtc, item.PrCreatedAtUtc,
            item.PrApprovedAtUtc, item.PrMergedAtUtc, item.QaStartedAtUtc,
            item.CompletedAtUtc,
            item.DorAcceptanceCriteriaDefined, item.DorDependenciesIdentified,
            item.DorWireframeAvailable, item.DodUnitTestsPassed,
            item.DodPeerReviewCompleted, item.DodMergedToMaster,
            item.DodStagingVerified, item.IsEscapedDefect, item.DefectRootCause,
            item.PickupLatencyHours, item.DevCycleTimeHours,
            item.PrReviewLatencyHours, item.PrMergeLatencyHours,
            item.QaTestingLatencyHours, item.TotalCycleTimeHours,
            item.EstimatedHours,
            item.DaysInCurrentStatus,
            item.QualityGateResults,
            item.ParentKey,
            item.BoardState,
            item.ExternalUrl
        );

        public Dictionary<string, bool> QualityGateResults
        {
            get
            {
                var results = Read<Dictionary<string, bool>>(item.QualityGateResultsJson) ?? [];

                results.TryAdd("dor-ac", item.DorAcceptanceCriteriaDefined);
                results.TryAdd("dor-dep", item.DorDependenciesIdentified);
                results.TryAdd("dor-wireframe", item.DorWireframeAvailable);
                results.TryAdd("dod-tests", item.DodUnitTestsPassed);
                results.TryAdd("dod-review", item.DodPeerReviewCompleted);
                results.TryAdd("dod-master", item.DodMergedToMaster);
                results.TryAdd("dod-staging", item.DodStagingVerified);

                return results;
            }
        }
    }

    public static IEnumerable<WorkItemDto> ToDtos(this IEnumerable<WorkItem> items) =>
        items.Select(item => item.ToDto());

    public static BlockerDto ToDto(this Blocker blocker) => new(
        blocker.Id, blocker.Title, blocker.Description, blocker.Category,
        blocker.SlaHoursLimit, blocker.WorkItemId, blocker.WorkItem?.Key,
        blocker.RaisedById, blocker.RaisedBy?.Name, blocker.SprintId,
        blocker.RaisedAtUtc, blocker.ResolvedAtUtc, blocker.ResolutionNotes,
        blocker.IsResolved, blocker.HoursWaiting, blocker.IsSlaBreached,
        blocker.BlockedHours
    );

    public static IEnumerable<BlockerDto> ToDtos(this IEnumerable<Blocker> blockers) =>
        blockers.Select(blocker => blocker.ToDto());

    public static DailyStandupDto ToDto(this DailyStandup standup) => new(
        standup.Id, standup.TeamMemberId,
        standup.TeamMember?.Name ?? "Member",
        standup.TeamMember?.Avatar ?? "",
        standup.StandupDate, standup.YesterdaySummary, standup.TodayPlan,
        standup.BlockersText, standup.MoodScore, standup.SprintId
    );

    public static IEnumerable<DailyStandupDto> ToDtos(this IEnumerable<DailyStandup> standups) =>
        standups.Select(standup => standup.ToDto());

    /// <param name="holidays">Days that are free anyway do not count as leave.</param>
    public static TeamLeaveDto ToDto(this TeamLeave leave, HolidayCalendar holidays) => new(
        leave.Id, leave.TeamMemberId,
        leave.TeamMember?.Name ?? "Member",
        leave.StartDate, leave.EndDate, leave.Reason,
        FormatLeaveType(leave.LeaveType), leave.Location, leave.IsApproved,
        leave.CountDays(holidays.DaysOffAt(leave.TeamMember?.Location ?? leave.Location)), leave.LeaveSlot.ToString(),
        leave.CreatedBy, leave.UpdatedBy
    );

    public static string FormatLeaveType(LeaveCategory category) => category switch
    {
        LeaveCategory.SickLeave => "Sick Leave",
        LeaveCategory.CompensatoryOff => "Comp Off",
        LeaveCategory.PublicHoliday => "Offshore Public Holiday",
        _ => "Privilege Leave"
    };

    public static MonthlyFeedbackDto ToDto(this Monthly1on1Feedback feedback) => new(
        feedback.Id, feedback.TeamMemberId,
        feedback.TeamMember?.Name ?? "Member",
        feedback.MonthYear, feedback.ScrumMasterFeedback, feedback.CdlFeedback,
        feedback.ClientFeedback, feedback.SelfReflection, feedback.SmRating,
        feedback.HappinessIndex, feedback.ActionItems, feedback.NextMonthGoals,
        feedback.AiSynthesizedStrengths, feedback.AiGrowthRecommendations,
        feedback.AiBurnoutRiskAssessment, feedback.CreatedAtUtc
    );

    public static IEnumerable<MonthlyFeedbackDto> ToDtos(this IEnumerable<Monthly1on1Feedback> feedbacks) =>
        feedbacks.Select(feedback => feedback.ToDto());

    public static RetroCardDto ToDto(this RetroCard card) => new(
        card.Id, card.SprintId, card.Category, card.Content,
        card.IsAnonymous ? null : card.AuthorId,
        card.IsAnonymous ? "Anonymous" : card.Author?.Name,
        card.IsAnonymous, card.UpvotesCount,
        JsonSerializer.Deserialize<List<Guid>>(card.UpvoterMemberIdsJson) ?? []
    );

    public static IEnumerable<RetroCardDto> ToDtos(this IEnumerable<RetroCard> cards) =>
        cards.Select(card => card.ToDto());

    public static RetroActionItemDto ToDto(this RetroActionItem item) => new(
        item.Id, item.SprintId, item.Title, item.AssigneeId,
        item.Assignee?.Name, item.DueDate, item.IsCompleted
    );

    public static IEnumerable<RetroActionItemDto> ToDtos(this IEnumerable<RetroActionItem> items) =>
        items.Select(item => item.ToDto());

    public static KudosDto ToDto(this KudosCard kudos) => new(
        kudos.Id, kudos.SenderId, kudos.Sender?.Name ?? "Teammate",
        kudos.ReceiverId, kudos.Receiver?.Name ?? "Teammate",
        kudos.Badge, kudos.Message,
        JsonSerializer.Deserialize<Dictionary<string, int>>(kudos.ReactionEmojisJson) ?? [],
        kudos.CreatedAtUtc
    );

    public static IEnumerable<KudosDto> ToDtos(this IEnumerable<KudosCard> cards) =>
        cards.Select(card => card.ToDto());

    public static PullRequestLogDto ToDto(this PullRequestReviewLog log) => new(
        log.Id, log.WorkItemId, log.WorkItem?.Title,
        log.AuthorId, log.Author?.Name ?? "Unknown",
        log.ReviewerId, log.Reviewer?.Name,
        log.SprintId, log.Sprint?.Name,
        log.PrNumber, log.PrTitle, log.PrUrl,
        log.TotalCommentsCount, log.ActionableCommentsCount,
        log.ReviewSummary, log.ReviewStatus.ToString(),
        log.CreatedAtUtc, log.MergedAtUtc
    );

    public static IEnumerable<PullRequestLogDto> ToDtos(this IEnumerable<PullRequestReviewLog> logs) =>
        logs.Select(log => log.ToDto());

    public static TechDebtItemDto ToDto(this TechDebtItem item) => new(
        item.Id, item.Title, item.Description,
        item.Severity, item.EstimatedHours, item.Status,
        item.PayoffSprintId, item.AssigneeId,
        item.Assignee?.Name, item.CreatedAtUtc
    );

    public static IEnumerable<TechDebtItemDto> ToDtos(this IEnumerable<TechDebtItem> items) =>
        items.Select(item => item.ToDto());

    public static TechTalkLogDto ToDto(this TechTalkLog log) => new(
        log.Id, log.Topic, log.PresenterId,
        log.Presenter?.Name, log.TalkDate,
        log.DurationMinutes, log.KeyTakeaways, log.SlidesUrl
    );

    public static IEnumerable<TechTalkLogDto> ToDtos(this IEnumerable<TechTalkLog> logs) =>
        logs.Select(log => log.ToDto());

    extension(Team team)
    {
        public TeamDto ToDto() => new(
            team.Id, team.Name, team.Slug, team.Description,
            team.JoinCode, team.IsActive, team.CreatedAtUtc,
            team.DorCriteria,
            team.DodCriteria
        );

        /// <summary>The squad's own list, or the default.</summary>
        public List<QualityGateCriterionDto> DorCriteria =>
            Read<List<QualityGateCriterionDto>>(team.DorChecklistJson) is { Count: > 0 } own ? own : DefaultDorCriteria;

        /// <summary>The squad's own list, or the default.</summary>
        public List<QualityGateCriterionDto> DodCriteria =>
            Read<List<QualityGateCriterionDto>>(team.DodChecklistJson) is { Count: > 0 } own ? own : DefaultDodCriteria;
    }

    public static IEnumerable<TeamDto> ToDtos(this IEnumerable<Team> teams) =>
        teams.Select(team => team.ToDto());

    public static readonly List<QualityGateCriterionDto> DefaultDorCriteria =
    [
        new("dor-ac", "Acceptance criteria are clear", "The Product Owner has checked them", true),
        new("dor-dep", "Dependencies are known", "Nothing we need from others is missing", true),
        new("dor-wireframe", "Design is attached", "A wireframe, API or diagram, if it needs one", false),
        new("dor-points", "Story is estimated", "The team agrees on the points", true)
    ];

    public static readonly List<QualityGateCriterionDto> DefaultDodCriteria =
    [
        new("dod-tests", "Tests pass", "In CI, including new tests", true),
        new("dod-review", "Code is reviewed", "By at least one person, comments are resolved", true),
        new("dod-master", "Merged", "Into the branch that is deployed", true),
        new("dod-staging", "Tested on staging", "By somebody other than the developer", true),
        new("dod-docs", "Documentation is updated", "If something changed for others", false)
    ];

    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Null when there is nothing or it cannot be read.</summary>
    private static T? Read<T>(string? json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json)) return null;

        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOpts);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
