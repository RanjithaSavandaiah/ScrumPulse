namespace ScrumPulse.Tests.Reports;

using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Reports;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using Xunit;

public class DeveloperReportBuilderTests
{
    // Mondays to Fridays. The second sprint is still running.
    private static readonly DateTime Now = new(2026, 1, 21, 12, 0, 0, DateTimeKind.Utc);
    private readonly Sprint _first = new() { Name = "Sprint 1", StartDate = Day(5), EndDate = Day(16), DailyWorkingHours = 8 };
    private readonly Sprint _second = new() { Name = "Sprint 2", StartDate = Day(19), EndDate = Day(30), DailyWorkingHours = 8 };

    private readonly TeamMember _anna = new() { Name = "Anna", Role = RoleType.Developer };
    private readonly TeamMember _bob = new() { Name = "Bob", Role = RoleType.Developer };

    private readonly List<TeamMember> _members;
    private readonly List<WorkItem> _items = [];
    private readonly List<WorkItem> _related = [];
    private readonly List<PullRequestReviewLog> _pullRequests = [];
    private readonly List<TeamLeave> _leaves = [];
    private readonly List<PublicHoliday> _holidays = [];
    private readonly List<DailyStandup> _standups = [];
    private readonly List<KudosCard> _kudos = [];
    private readonly List<Blocker> _blockers = [];

    public DeveloperReportBuilderTests() => _members = [_anna, _bob];

    private static DateTime Day(int day) => new(2026, 1, day, 0, 0, 0, DateTimeKind.Utc);

    private DeveloperReportDto Build(params Sprint[] sprints) => DeveloperReportBuilder.Build(new DeveloperReportData(
        "Squad", sprints is [] ? [_first, _second] : sprints, _members, _items, _related, _pullRequests, _leaves, new HolidayCalendar(_holidays), _standups, _kudos, _blockers, Now));

    [Fact]
    public void Capacity_IsWithoutPublicHolidays()
    {
        Add(_anna, "SP-1");
        var before = FiguresOf(_anna).Context.CapacityHours;

        _holidays.Add(new PublicHoliday { Date = new(2026, 1, 6) });
        _leaves.Add(new TeamLeave { TeamMemberId = _anna.Id, StartDate = Day(6), EndDate = Day(6) });

        Assert.Equal(before - 8, FiguresOf(_anna).Context.CapacityHours);
    }

    private DeveloperFiguresDto FiguresOf(TeamMember member) => Build().Developers.Single(developer => developer.MemberId == member.Id);

    private WorkItem Add(
        TeamMember assignee, string key, WorkItemType type = WorkItemType.TaskPbi, WorkItemStatus status = WorkItemStatus.Done,
        string? parent = null, Sprint? sprint = null, double? hours = 4, DateTime? completed = null, string? title = null)
    {
        var item = new WorkItem
        {
            Key = key, Title = title ?? key, Type = type, Status = status, ParentKey = parent, AssigneeId = assignee.Id, EstimatedHours = hours,
            SprintId = (sprint ?? _first).Id, CreatedAtUtc = Day(5),
            CompletedAtUtc = status == WorkItemStatus.Done ? completed ?? Day(8).AddHours(12) : null
        };
        _items.Add(item);
        return item;
    }

    private void AddPullRequests(TeamMember author, ReviewStatusType status, int count = 1) =>
        _pullRequests.AddRange(Enumerable.Range(0, count).Select(_ => new PullRequestReviewLog { AuthorId = author.Id, SprintId = _first.Id, ReviewStatus = status }));

    [Fact]
    public void Order_IsTheAverageOfTheFourPositions()
    {
        // Bob is first in three of four, Anna in one.
        Add(_anna, "A-1", hours: 2); Add(_anna, "A-2", hours: 2); Add(_anna, "A-3", hours: 2);
        Add(_bob, "B-1", hours: 30); Add(_bob, "B-2", hours: 10);
        AddPullRequests(_bob, ReviewStatusType.Merged, 2);
        AddPullRequests(_anna, ReviewStatusType.Closed);

        var report = Build();

        Assert.Equal(["Bob", "Anna"], report.Developers.Select(developer => developer.Name));
        var bob = report.Developers[0];
        Assert.Equal((1, 2, 1, 1, 1),
            (bob.Position, bob.Finished.Position, bob.EstimatedHours.Position, bob.PullRequestsRaised.Position, bob.PullRequestsMerged.Position));
        Assert.Equal((2.0, 40.0, 2.0, 2.0),
            (bob.Finished.Value, bob.EstimatedHours.Value, bob.PullRequestsRaised.Value, bob.PullRequestsMerged.Value));
    }

    [Fact]
    public void SameValue_GivesTheSamePositionAndATieGoesToWhoFinishedMore()
    {
        Add(_anna, "A-1", hours: 4);
        Add(_bob, "B-1", hours: 1); Add(_bob, "B-2", hours: 1);

        var developers = Build().Developers;

        Assert.Equal("Bob", developers[0].Name);
        Assert.Equal((1, 1), (developers[0].PullRequestsRaised.Position, developers[1].PullRequestsRaised.Position));
    }

    [Fact]
    public void OnlyActiveDevelopers_AreInTheReport()
    {
        _members.AddRange(
            new TeamMember { Name = "Quinn", Role = RoleType.QaEngineer },
            new TeamMember { Name = "Gone", Role = RoleType.Developer, IsActive = false });

        Assert.Equal(["Anna", "Bob"], Build().Developers.Select(developer => developer.Name));
    }

    [Fact]
    public void SomebodyWhoWasHardlyThere_IsListedWithoutAPosition()
    {
        var third = new Sprint { Name = "Sprint 0", StartDate = new(2025, 12, 22), EndDate = new(2026, 1, 2) };
        Add(_anna, "A-1"); Add(_anna, "A-2", sprint: _second);
        Add(_bob, "B-1"); Add(_bob, "B-2"); Add(_bob, "B-3");

        var developers = Build(third, _first, _second).Developers;

        Assert.Equal(("Anna", 1), (developers[0].Name, developers[0].Position));
        Assert.Equal(("Bob", (int?)null, (int?)null), (developers[1].Name, developers[1].Position, developers[1].Finished.Position));
        Assert.Equal((3, 1), (developers[1].Finished.Value, developers[0].Finished.Position));
    }

    [Fact]
    public void AStoryWithTasks_IsNotCountedNextToItsTasks()
    {
        Add(_anna, "S-1", WorkItemType.UserStory, hours: 20);
        Add(_anna, "T-1", parent: "S-1");
        Add(_anna, "T-2", parent: "S-1");
        Add(_anna, "S-2", WorkItemType.UserStory);
        Add(_anna, "S-3", WorkItemType.UserStory);
        Add(_anna, "B-1", WorkItemType.Bug, WorkItemStatus.Backlog, parent: "S-3");

        var anna = FiguresOf(_anna);

        Assert.Equal((4, 16), (anna.Finished.Value, anna.EstimatedHours.Value));
        Assert.Equal(["T-1", "T-2", "S-2", "S-3"], anna.Items.Select(item => item.Key));
        Assert.Equal(3, anna.Context.StoriesAndBugsFinished);
    }

    [Fact]
    public void AnItemClosedAtTheEndAndCreatedAgain_IsCountedOnce()
    {
        Add(_anna, "T-1", parent: "S-1", title: "Build the form", completed: Day(16).AddHours(15));
        Add(_anna, "T-2", parent: "S-1", title: "build the  FORM", sprint: _second, completed: Day(20));

        var report = Build();
        var anna = report.Developers[0];

        Assert.Equal((1, 1), (anna.Finished.Value, report.CarriedOver));
        Assert.Equal([0, 1], anna.FinishedPerSprint);
        Assert.Equal("T-2", anna.Items.Single(item => item.Key == "T-1").CarriedInto);
    }

    [Theory]
    [InlineData(8, "S-1", "Build the form")]
    [InlineData(16, "S-2", "Build the form")]
    [InlineData(16, "S-1", "Test the form")]
    public void OtherWork_IsNotTakenForACopy(int completedOn, string parent, string title)
    {
        Add(_anna, "T-1", parent: "S-1", title: "Build the form", completed: Day(completedOn).AddHours(12));
        Add(_anna, "T-2", parent: parent, title: title, sprint: _second, completed: Day(20));

        Assert.Equal(2, FiguresOf(_anna).Finished.Value);
    }

    [Fact]
    public void ItemsWithoutAnEstimate_AreMentioned()
    {
        Add(_anna, "T-1", hours: null);
        Add(_anna, "T-2", hours: 3.5);

        var report = Build();

        Assert.Equal((1, 3.5), (report.WithoutEstimate, report.Developers[0].EstimatedHours.Value));
    }

    [Fact]
    public void Capacity_IsLoweredByLeaveAndEndsToday()
    {
        // Ten days in the first sprint, two of them off, and three days of the second one so far.
        Add(_anna, "T-1"); Add(_anna, "T-2", sprint: _second);
        _leaves.Add(new TeamLeave { TeamMemberId = _anna.Id, StartDate = Day(8), EndDate = Day(9) });
        _standups.Add(new DailyStandup { TeamMemberId = _bob.Id, SprintId = _first.Id });

        var anna = FiguresOf(_anna).Context;

        Assert.Equal((2, 88, 2), (anna.SprintsActive, anna.CapacityHours, anna.LeaveDays));
        Assert.Equal((1, 80), (FiguresOf(_bob).Context.SprintsActive, FiguresOf(_bob).Context.CapacityHours));
    }

    [Fact]
    public void ABugReportedAfterTheWork_CountsAsABugfix()
    {
        foreach (var story in new[] { "S-1", "S-2", "S-3" }) Add(_anna, $"T-{story}", parent: story).ParentType = WorkItemType.UserStory;
        _items.ForEach(item => item.ParentStatus = WorkItemStatus.InQa);
        _related.AddRange(
            new WorkItem { Key = "B-1", Type = WorkItemType.Bug, ParentKey = "S-1", CreatedAtUtc = Day(12) },
            new WorkItem { Key = "B-2", Type = WorkItemType.Bug, ParentKey = "S-2", CreatedAtUtc = Day(6) },
            new WorkItem { Key = "B-3", Type = WorkItemType.Bug, ParentKey = "S-3", CreatedAtUtc = Day(12), BoardState = "Removed" });

        var context = FiguresOf(_anna).Context;

        Assert.Equal((3, 1), (context.StoriesAndBugsFinished, context.NeededBugfix));
    }

    [Fact]
    public void StoriesAndBugs_AreCountedOncePerState()
    {
        Add(_anna, "S-1", WorkItemType.UserStory);
        Add(_anna, "S-2", WorkItemType.UserStory, WorkItemStatus.InQa);
        Add(_anna, "S-3", WorkItemType.UserStory, WorkItemStatus.PrCreated);
        Add(_anna, "S-4", WorkItemType.UserStory, WorkItemStatus.Backlog);
        Add(_anna, "S-5", WorkItemType.UserStory, WorkItemStatus.Backlog).BoardState = "removed";
        Add(_anna, "T-1", parent: "S-1");
        Add(_anna, "T-2", parent: "B-9").ParentStatus = WorkItemStatus.InProgress;
        Add(_anna, "T-3", parent: "B-9");
        Add(_anna, "T-4", parent: "E-1").ParentType = WorkItemType.TechDebtSpike;
        _items.Single(item => item.Key == "T-2").ParentType = WorkItemType.Bug;
        Add(_anna, "T-5");

        var anna = FiguresOf(_anna);

        Assert.Equal(new ItemStatesDto(5, 1, 1, 1, 1, 1), anna.Stories);
        Assert.Equal(new ItemStatesDto(1, 0, 0, 1, 0, 0), anna.Bugs);
    }

    [Fact]
    public void Context_ShowsReviewsWaitsAndOpenPullRequests()
    {
        AddPullRequests(_anna, ReviewStatusType.Merged, 2);
        AddPullRequests(_anna, ReviewStatusType.InReview);
        AddPullRequests(_anna, ReviewStatusType.Closed);
        _pullRequests.Add(new PullRequestReviewLog { AuthorId = _bob.Id, ReviewerId = _anna.Id, SprintId = _first.Id });
        _kudos.Add(new KudosCard { ReceiverId = _anna.Id });
        foreach (var (key, hours) in new[] { ("T-1", 2), ("T-2", 4), ("T-3", 7), ("T-4", 8) })
        {
            var item = Add(_anna, key, completed: Day(7).AddHours(9 + hours));
            item.PickedUpAtUtc = Day(7).AddHours(9);
            (item.PrCreatedAtUtc, item.PrApprovedAtUtc) = (Day(7).AddHours(9), Day(7).AddHours(12));
        }

        var context = FiguresOf(_anna).Context;

        Assert.Equal((1, 1, 1, 1), (context.PullRequestsOpen, context.PullRequestsAbandoned, context.ReviewsGiven, context.KudosReceived));
        Assert.Equal((3, 5.5), (context.ReviewWaitHours, context.CycleTimeHours));
    }

    [Fact]
    public void Period_EndsTodayWhileASprintIsRunning()
    {
        var running = Build();
        var finished = Build(_first);

        Assert.Equal(("Sprint 2", Day(5), Day(21)), (running.RunningSprint, running.FirstDay, running.LastDay));
        Assert.Equal((null, Day(16)), (finished.RunningSprint, finished.LastDay));
        Assert.All(running.Developers, developer => Assert.Null(developer.Position));
    }

    [Fact]
    public void SquadResults_AreOfSprintsThatHaveEnded()
    {
        (_first.CommittedStoryPoints, _first.Goal, _second.CommittedStoryPoints) = (10, "Pay by invoice", 50);
        var story = Add(_anna, "S-1", WorkItemType.UserStory, completed: Day(9));
        (story.StoryPoints, story.PickedUpAtUtc, story.PrCreatedAtUtc, story.PrApprovedAtUtc) = (6, Day(6).AddHours(9), Day(6).AddHours(9), Day(6).AddHours(12));
        Add(_bob, "B-1", WorkItemType.Bug, completed: Day(12)).IsEscapedDefect = true;
        Add(_bob, "T-1").StoryPoints = 0;
        Add(_bob, "S-2", WorkItemType.UserStory).BoardState = "Removed";
        Add(_bob, "S-3", WorkItemType.UserStory, sprint: _second, completed: Day(20));
        _blockers.AddRange(
            new Blocker { SprintId = _first.Id, ResolvedAtUtc = Day(6) },
            new Blocker { SprintId = _first.Id, ResolvedAtUtc = Day(6), WasSlaBreachedOnResolution = true },
            new Blocker { SprintId = _second.Id });

        var squad = Build().Squad;

        Assert.Equal((90, 9, 1, 1, 1), (squad.Overall.DeliveredPercent, squad.Overall.DeliveredPoints, squad.Overall.StoriesDelivered, squad.Overall.BugsFixed, squad.Overall.BugsFromProduction));
        Assert.Equal((5.5, 3, 1, 2), (squad.Overall.LeadTimeDays, squad.Overall.ReviewWaitHours, squad.Overall.BlockersInTime, squad.Overall.BlockersTotal));
        Assert.NotNull(squad.Overall.CycleTimeHours);
        Assert.Equal(new SprintResultDto("Sprint 1", "Pay by invoice", 10, 9, 1, 1), squad.Sprints[0]);
        Assert.Equal([("S-3", "Sprint 2"), ("B-1", "Sprint 1"), ("S-1", "Sprint 1")], squad.Delivered.Select(item => (item.Key, item.Sprint)));
        Assert.Null(squad.Earlier);
    }

    [Fact]
    public void SquadResults_CompareTheTwoHalves()
    {
        var third = new Sprint { Name = "Sprint 0", StartDate = new(2025, 12, 22), EndDate = new(2026, 1, 2) };
        var middle = new Sprint { Name = "Holidays", StartDate = new(2026, 1, 2), EndDate = new(2026, 1, 3) };
        Add(_anna, "S-0", WorkItemType.UserStory, sprint: middle);
        Add(_anna, "S-1", WorkItemType.UserStory, sprint: third);
        Add(_anna, "S-2", WorkItemType.UserStory); Add(_anna, "S-3", WorkItemType.UserStory);

        var squad = Build(third, middle, _first, _second).Squad;

        Assert.Equal(4, squad.Overall.StoriesDelivered);
        Assert.Equal((1, 2), (squad.Earlier?.StoriesDelivered, squad.Later?.StoriesDelivered));
        Assert.Null(squad.Overall.DeliveredPercent);
    }

    [Fact]
    public void SquadResults_AreOfTheRunningSprintWhenThereIsNoOther()
    {
        Add(_anna, "S-1", WorkItemType.UserStory, sprint: _second);

        Assert.Equal(1, Build(_second).Squad.Overall.StoriesDelivered);
    }
}
