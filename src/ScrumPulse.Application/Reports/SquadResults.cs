namespace ScrumPulse.Application.Reports;

using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;

/// <summary>What the squad delivered together. Nobody is named, so it can be shown to a client.</summary>
internal static class SquadResults
{
    public static SquadResultsDto Of(DeveloperReportData data)
    {
        WorkItem[] done = [.. data.Items.Where(item => item.Status == WorkItemStatus.Done && !ReportFigures.IsRemoved(item.BoardState))];

        Sprint[] ended = [.. data.Sprints.Where(sprint => sprint.EndDate.Date < data.Now.Date)];
        // Both halves have the same number of sprints. With an odd number, the middle one is in neither.
        var half = ended.Length / 2;
        var sprintNames = data.Sprints.ToDictionary(sprint => sprint.Id, sprint => sprint.Name);

        return new SquadResultsDto(
            FiguresOf(ended.Length > 0 ? ended : [.. data.Sprints]),
            half == 0 ? null : FiguresOf(ended[..half]),
            half == 0 ? null : FiguresOf(ended[^half..]),
            [.. data.Sprints.Select(sprint => new SprintResultDto(
                sprint.Name,
                sprint.Goal,
                sprint.CommittedStoryPoints,
                PointsOf(sprint),
                done.Count(item => item.SprintId == sprint.Id && item.Type == WorkItemType.UserStory),
                done.Count(item => item.SprintId == sprint.Id && item.Type == WorkItemType.Bug)))],
            [.. done
                .Where(item => ReportFigures.IsStoryOrBug(item.Type))
                .OrderByDescending(item => item.CompletedAtUtc)
                .Select(item => new DeliveredItemDto(item.Key, item.Title, item.Type, sprintNames[item.SprintId!.Value], item.CompletedAtUtc))]);

        int PointsOf(Sprint sprint) => done.Where(item => item.SprintId == sprint.Id).Sum(item => item.StoryPoints);

        SquadFiguresDto FiguresOf(Sprint[] sprints)
        {
            Guid?[] ids = [.. sprints.Select(sprint => (Guid?)sprint.Id)];
            WorkItem[] items = [.. done.Where(item => ids.Contains(item.SprintId))];
            WorkItem[] storiesAndBugs = [.. items.Where(item => ReportFigures.IsStoryOrBug(item.Type))];
            Blocker[] blockers = [.. data.Blockers.Where(blocker => ids.Contains(blocker.SprintId))];
            Sprint[] planned = [.. sprints.Where(sprint => sprint.CommittedStoryPoints > 0)];

            return new SquadFiguresDto(
                planned.Length == 0 ? null : Math.Round(100.0 * planned.Sum(PointsOf) / planned.Sum(sprint => sprint.CommittedStoryPoints)),
                items.Sum(item => item.StoryPoints),
                items.Count(item => item.Type == WorkItemType.UserStory),
                items.Count(item => item.Type == WorkItemType.Bug),
                items.Count(item => item.IsEscapedDefect),
                ReportFigures.Median(storiesAndBugs.Select(item => (item.CompletedAtUtc - item.CreatedAtUtc)?.TotalDays)),
                ReportFigures.Median(storiesAndBugs.Select(item => item.TotalCycleTimeHours)),
                ReportFigures.Average(items.Select(item => item.PrReviewLatencyHours)),
                blockers.Count(blocker => blocker is { IsResolved: true, IsSlaBreached: false }),
                blockers.Length);
        }
    }
}
