namespace ScrumPulse.Application.Reports;

using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;

/// <param name="Sprints">In order, the first one first.</param>
/// <param name="Related">Parents of the items, and bugs reported on them later. They can be in any sprint.</param>
public sealed record DeveloperReportData(
    string SquadName,
    IReadOnlyList<Sprint> Sprints,
    IReadOnlyList<TeamMember> Members,
    IReadOnlyList<WorkItem> Items,
    IReadOnlyList<WorkItem> Related,
    IReadOnlyList<PullRequestReviewLog> PullRequests,
    IReadOnlyList<TeamLeave> Leaves,
    HolidayCalendar Holidays,
    IReadOnlyList<DailyStandup> Standups,
    IReadOnlyList<KudosCard> Kudos,
    IReadOnlyList<Blocker> Blockers,
    DateTime Now);

/// <summary>What each developer finished in a number of sprints, with the context to judge it fairly.</summary>
public sealed class DeveloperReportBuilder
{
    private readonly DeveloperReportData _data;
    private readonly Dictionary<Guid, int> _sprintIndex;
    private readonly Dictionary<string, WorkItem> _itemsByKey;
    private readonly HashSet<string> _keysWithTasks;
    private readonly ILookup<string, WorkItem> _bugsByParent;
    private readonly Dictionary<Guid, string> _carriedInto;

    private DeveloperReportBuilder(DeveloperReportData data)
    {
        _data = data;
        _sprintIndex = data.Sprints.Index().ToDictionary(sprint => sprint.Item.Id, sprint => sprint.Index);

        WorkItem[] all = [.. data.Items.Concat(data.Related).DistinctBy(item => item.Id)];
        _itemsByKey = all.DistinctBy(item => item.Key).ToDictionary(item => item.Key);
        _keysWithTasks = [.. all.Where(item => item.ParentKey is not null && !IsStoryOrBug(item.Type)).Select(item => item.ParentKey!)];
        _bugsByParent = all.Where(item => item is { Type: WorkItemType.Bug, ParentKey: not null }).ToLookup(item => item.ParentKey!);
        _carriedInto = FindCarriedItems();
    }

    public static DeveloperReportDto Build(DeveloperReportData data) => new DeveloperReportBuilder(data).Build();

    private DeveloperReportDto Build()
    {
        var developers = Rank([.. _data.Members
            .Where(member => member is { Role: RoleType.Developer, IsActive: true })
            .Select(Measure)]);

        var today = _data.Now.Date;
        var last = _data.Sprints[^1];
        var isRunning = last.EndDate.Date >= today;

        return new DeveloperReportDto(
            _data.SquadName,
            [.. _data.Sprints.Select(sprint => new ReportSprintDto(sprint.Id, sprint.Name, sprint.StartDate, sprint.EndDate))],
            isRunning ? last.Name : null,
            _data.Sprints[0].StartDate.Date,
            isRunning ? today : last.EndDate.Date,
            SquadResults.Of(_data),
            developers,
            developers.Sum(developer => developer.Items.Count(item => item.CarriedInto is not null)),
            developers.Sum(developer => developer.Items.Count(item => item is { CarriedInto: null, EstimatedHours: null })),
            _data.Items.Max(item => item.LastSyncedAtUtc),
            _data.Now);
    }

    private DeveloperFiguresDto Measure(TeamMember developer)
    {
        WorkItem[] assigned = [.. _data.Items.Where(item => item.AssigneeId == developer.Id)];
        PullRequestReviewLog[] raised = [.. _data.PullRequests.Where(pullRequest => pullRequest.AuthorId == developer.Id)];

        // When a story has tasks, the tasks are counted and not the story as well.
        WorkItem[] done = [.. assigned.Where(item =>
            item.Status == WorkItemStatus.Done && !IsRemoved(item.BoardState) && !_keysWithTasks.Contains(item.Key))];
        WorkItem[] counted = [.. done.Where(item => !_carriedInto.ContainsKey(item.Id))];

        var activeSprints = SprintsWithWorkOf(developer, assigned, raised);
        var (capacity, leaveDays) = CapacityOf(developer, activeSprints);
        var finished = StoriesAndBugsFinished(assigned, counted);
        List<StoryOrBug> workedOn = [.. assigned.Select(StoryOrBugOf).OfType<StoryOrBug>().DistinctBy(item => item.Key)];

        var merged = raised.Count(pullRequest => pullRequest.ReviewStatus == ReviewStatusType.Merged);
        var abandoned = raised.Count(pullRequest => pullRequest.ReviewStatus == ReviewStatusType.Closed);

        return new DeveloperFiguresDto(
            developer.Id,
            developer.Name,
            null,
            new MeasureDto(counted.Length, null),
            new MeasureDto(Math.Round(counted.Sum(item => item.EstimatedHours ?? 0), 1), null),
            new MeasureDto(raised.Length, null),
            new MeasureDto(merged, null),
            new DeveloperContextDto(
                activeSprints.Count,
                capacity,
                leaveDays,
                finished.Count,
                finished.Count(item => NeededBugfix(item.Key, item.Value)),
                raised.Length - merged - abandoned,
                abandoned,
                _data.PullRequests.Count(pullRequest => pullRequest.ReviewerId == developer.Id && pullRequest.AuthorId != developer.Id),
                ReportFigures.Average(assigned.Select(item => item.PrReviewLatencyHours)),
                ReportFigures.Median(counted.Select(item => item.TotalCycleTimeHours)),
                _data.Kudos.Count(kudos => kudos.ReceiverId == developer.Id)),
            CountStates(workedOn, WorkItemType.UserStory),
            CountStates(workedOn, WorkItemType.Bug),
            [.. _data.Sprints.Select(sprint => counted.Count(item => item.SprintId == sprint.Id))],
            [.. done.OrderBy(IndexOfSprint).ThenBy(item => item.CompletedAtUtc).Select(ToReportItem)]);
    }

    private ReportItemDto ToReportItem(WorkItem item) => new(
        item.Key,
        item.Title,
        item.Type,
        _data.Sprints[IndexOfSprint(item)].Name,
        item.EstimatedHours,
        item.CompletedAtUtc,
        item.ParentKey,
        _carriedInto.GetValueOrDefault(item.Id));

    /// <summary>The order is the average of the four positions. A tie goes to whoever finished more.</summary>
    private List<DeveloperFiguresDto> Rank(DeveloperFiguresDto[] developers)
    {
        var others = developers.ToLookup(WasThereLongEnough);
        DeveloperFiguresDto[] compared = [.. others[true]];

        var ranked = compared
            .Select(developer => developer with
            {
                Finished = Place(developer, figures => figures.Finished),
                EstimatedHours = Place(developer, figures => figures.EstimatedHours),
                PullRequestsRaised = Place(developer, figures => figures.PullRequestsRaised),
                PullRequestsMerged = Place(developer, figures => figures.PullRequestsMerged)
            })
            .OrderBy(developer => developer.Finished.Position + developer.EstimatedHours.Position
                + developer.PullRequestsRaised.Position + developer.PullRequestsMerged.Position)
            .ThenByDescending(developer => developer.Finished.Value)
            .ThenBy(developer => developer.Name)
            .Index()
            .Select(place => place.Item with { Position = place.Index + 1 });

        return [.. ranked, .. others[false].OrderBy(developer => developer.Name)];

        MeasureDto Place(DeveloperFiguresDto developer, Func<DeveloperFiguresDto, MeasureDto> measure)
        {
            var own = measure(developer);
            return own with { Position = 1 + compared.Count(other => measure(other).Value > own.Value) };
        }
    }

    private bool WasThereLongEnough(DeveloperFiguresDto developer) =>
        developer.Context.SprintsActive > 0 && developer.Context.SprintsActive * 2 >= _data.Sprints.Count;

    /// <summary>
    /// Closed on the last day of a sprint, and in the next one with the same title under the same parent: that is one
    /// piece of work, not two.
    /// </summary>
    private Dictionary<Guid, string> FindCarriedItems()
    {
        Dictionary<Guid, string> carried = [];

        foreach (var sameWork in _data.Items.GroupBy(item => item.TitleFingerprint ?? TitleFingerprint.Of(item.ParentKey, item.Title)))
        {
            foreach (var item in sameWork)
            {
                var index = IndexOfSprint(item);
                var closedAtTheEnd = item.Status == WorkItemStatus.Done && item.CompletedAtUtc >= _data.Sprints[index].EndDate.Date;

                if (closedAtTheEnd && sameWork.FirstOrDefault(other => IndexOfSprint(other) == index + 1) is { } copy)
                {
                    carried[item.Id] = copy.Key;
                }
            }
        }

        return carried;
    }

    private int IndexOfSprint(WorkItem item) => _sprintIndex[item.SprintId!.Value];

    private List<Sprint> SprintsWithWorkOf(TeamMember developer, WorkItem[] assigned, PullRequestReviewLog[] raised) =>
        [.. _data.Sprints.Where(sprint =>
            assigned.Any(item => item.SprintId == sprint.Id) ||
            raised.Any(pullRequest => pullRequest.SprintId == sprint.Id) ||
            _data.Standups.Any(standup => standup.TeamMemberId == developer.Id && standup.SprintId == sprint.Id))];

    private (double Hours, double LeaveDays) CapacityOf(TeamMember developer, List<Sprint> sprints)
    {
        double hours = 0, leaveDays = 0;
        var holidays = _data.Holidays.DaysOffAt(developer.Location);

        foreach (var sprint in sprints)
        {
            var lastDay = sprint.EndDate.Date < _data.Now.Date ? sprint.EndDate.Date : _data.Now.Date;
            var workingDays = WorkingHoursCalculator.CountWorkingDays(sprint.StartDate, lastDay, holidays);
            var daysOff = Math.Min(workingDays, _data.Leaves
                .Where(leave => leave.TeamMemberId == developer.Id)
                .Sum(leave => leave.WorkingDaysWithin(sprint.StartDate, lastDay, holidays)));

            leaveDays += daysOff;
            hours += (workingDays - daysOff) * sprint.DailyWorkingHours;
        }

        return (Math.Round(hours), leaveDays);
    }

    /// <summary>Each story or bug once, with the moment its development was finished.</summary>
    private Dictionary<string, DateTime?> StoriesAndBugsFinished(WorkItem[] assigned, WorkItem[] counted)
    {
        var throughTasks = counted
            .Where(item => !IsStoryOrBug(item.Type) && StoryOrBugOf(item) is not null)
            .Select(item => (Key: item.ParentKey!, FinishedAt: item.CompletedAtUtc));

        var directly = assigned
            .Where(item => IsStoryOrBug(item.Type) && item.Status >= WorkItemStatus.Merged && !IsRemoved(item.BoardState))
            .Select(item => (item.Key, FinishedAt: item.PrMergedAtUtc ?? item.QaStartedAtUtc ?? item.CompletedAtUtc));

        return throughTasks.Concat(directly)
            .GroupBy(item => item.Key)
            .ToDictionary(group => group.Key, group => group.Max(item => item.FinishedAt));
    }

    private bool NeededBugfix(string key, DateTime? finishedAt) =>
        _bugsByParent[key].Any(bug => !IsRemoved(bug.BoardState) && bug.CreatedAtUtc > finishedAt);

    private sealed record StoryOrBug(string Key, WorkItemType Type, WorkItemStatus Status, string? BoardState);

    private StoryOrBug? StoryOrBugOf(WorkItem item)
    {
        if (IsStoryOrBug(item.Type)) return new StoryOrBug(item.Key, item.Type, item.Status, item.BoardState);
        if (item.ParentKey is not { } parentKey) return null;

        var parent = _itemsByKey.TryGetValue(parentKey, out var known)
            ? new StoryOrBug(parentKey, known.Type, known.Status, known.BoardState)
            : item is { ParentType: { } type, ParentStatus: { } status } ? new StoryOrBug(parentKey, type, status, item.ParentBoardState) : null;

        return parent is not null && IsStoryOrBug(parent.Type) ? parent : null;
    }

    private static ItemStatesDto CountStates(List<StoryOrBug> items, WorkItemType type)
    {
        StoryOrBug[] ofType = [.. items.Where(item => item.Type == type)];
        WorkItemStatus[] states = [.. ofType.Where(item => !IsRemoved(item.BoardState)).Select(item => item.Status)];

        return new ItemStatesDto(
            ofType.Length,
            states.Count(status => status == WorkItemStatus.Done),
            states.Count(status => status is WorkItemStatus.Merged or WorkItemStatus.InQa),
            states.Count(status => status is WorkItemStatus.InProgress or WorkItemStatus.PrCreated or WorkItemStatus.PrApproved),
            states.Count(status => status == WorkItemStatus.Backlog),
            ofType.Length - states.Length);
    }

    private static bool IsStoryOrBug(WorkItemType type) => ReportFigures.IsStoryOrBug(type);

    private static bool IsRemoved(string? boardState) => ReportFigures.IsRemoved(boardState);
}
