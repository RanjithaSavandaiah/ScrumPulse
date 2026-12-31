namespace ScrumPulse.Infrastructure.Demo;

using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Persistence;

/// <summary>Adds one sample squad. Keeps the numbers, dates and links between the records right.</summary>
internal sealed class DemoSquad
{
    private static readonly string[] ReviewThemes = ["ErrorHandling", "TestCoverage", "NamingAndReadability", "Documentation", "ErrorHandling", "Performance"];

    /// <summary>Sprint, person, first and last day, and what somebody would say about it.</summary>
    private readonly List<(Sprint Sprint, WorkItem Item, TeamMember Owner, double PickedUp, double? PullRequest, double? Done)> _work = [];
    private readonly Dictionary<Guid, int> _sprintsAgo = [];
    private readonly AppDbContext _dbContext;
    private int _pullRequestNumber;

    public DemoSquad(AppDbContext dbContext, DemoCalendar calendar, string name, string description, string joinCode, int firstPullRequest)
    {
        _dbContext = dbContext;
        _pullRequestNumber = firstPullRequest;
        Calendar = calendar;
        Team = new Team { Name = name, Slug = name.ToLowerInvariant().Replace(' ', '-'), Description = description, JoinCode = joinCode };
        dbContext.Teams.Add(Team);
    }

    public Team Team { get; }

    public DemoCalendar Calendar { get; }

    public T Add<T>(T entity) where T : BaseEntity
    {
        entity.TeamId = Team.Id;
        _dbContext.Add(entity);
        return entity;
    }

    public TeamMember Member(string name, RoleType role, string location, string timeZone, int wipLimit = 3) => Add(new TeamMember
    {
        Name = name,
        Email = $"{string.Join('.', Words(name)).ToLowerInvariant()}@example.com",
        Role = role,
        Location = location,
        TimeZone = timeZone,
        Avatar = string.Concat(Words(name).Select(word => word[0])),
        ActiveWipLimit = wipLimit
    });

    /// <summary>Spider and Man, or Ms and Marvel.</summary>
    private static string[] Words(string name) => name.Split([' ', '-', '.'], StringSplitOptions.RemoveEmptyEntries);

    public Sprint Sprint(string name, int sprintsAgo, string goal, int committed, int confidence = 8, string? notes = null)
    {
        var sprint = Add(new Sprint
        {
            Name = name,
            Goal = goal,
            StartDate = Calendar.Day(sprintsAgo, 1),
            EndDate = Calendar.Day(sprintsAgo, DemoCalendar.SprintDays),
            IsActive = sprintsAgo == 0,
            CommittedStoryPoints = committed,
            ConfidenceScore = confidence,
            ConfidenceNotes = notes,
            DailyWorkingHours = 8,
            CreatedAtUtc = Calendar.At(sprintsAgo, -1)
        });
        _sprintsAgo[sprint.Id] = sprintsAgo;
        return sprint;
    }

    /// <summary>An item that nobody has started.</summary>
    /// <param name="created">Day of the sprint. Up to 1 it was planned, later it was added while the sprint was running.</param>
    public WorkItem Planned(Sprint? sprint, WorkItemType type, string title, int points, TeamMember? owner = null, double created = -0.5)
    {
        var sprintsAgo = sprint is null ? 0 : _sprintsAgo[sprint.Id];

        return Add(new WorkItem
        {
            Key = $"{WorkItem.KeyPrefix}{++Team.LastWorkItemNumber}",
            Title = title,
            Type = type,
            StoryPoints = points,
            EstimatedHours = points * 4,
            AssigneeId = owner?.Id,
            SprintId = sprint?.Id,
            CreatedAtUtc = Calendar.At(sprintsAgo, created),
            Description = type == WorkItemType.UserStory
                ? $"**Acceptance Criteria (DoR):**\n- A customer can use it on a phone and on a computer.\n- It is clear what happened when something goes wrong."
                : string.Empty
        });
    }

    /// <summary>An item on its way through the stages. Each day is a day of the sprint, 3.5 is noon of the third day.</summary>
    public WorkItem Started(
        Sprint sprint,
        WorkItemType type,
        string title,
        int points,
        TeamMember owner,
        double pickedUp,
        TeamMember? reviewer = null,
        double? pullRequest = null,
        double? approved = null,
        double? merged = null,
        double? testing = null,
        double? done = null,
        double created = -0.5)
    {
        var item = Planned(sprint, type, title, points, owner, created);
        var sprintsAgo = _sprintsAgo[sprint.Id];

        item.PickedUpAtUtc = Calendar.At(sprintsAgo, pickedUp);
        item.PrCreatedAtUtc = When(pullRequest);
        item.PrApprovedAtUtc = When(approved);
        item.PrMergedAtUtc = When(merged);
        item.QaStartedAtUtc = When(testing);
        item.CompletedAtUtc = When(done);
        item.Status =
            done is not null ? WorkItemStatus.Done
            : testing is not null ? WorkItemStatus.InQa
            : merged is not null ? WorkItemStatus.Merged
            : approved is not null ? WorkItemStatus.PrApproved
            : pullRequest is not null ? WorkItemStatus.PrCreated
            : WorkItemStatus.InProgress;

        item.DodUnitTestsPassed = item.Status >= WorkItemStatus.PrApproved;
        item.DodPeerReviewCompleted = item.Status >= WorkItemStatus.PrApproved;
        item.DodMergedToMaster = item.Status >= WorkItemStatus.Merged;
        item.DodStagingVerified = item.Status == WorkItemStatus.Done;

        if (pullRequest is not null) AddPullRequest(item, sprint, owner, reviewer);
        _work.Add((sprint, item, owner, pickedUp, pullRequest, done));
        return item;

        DateTime? When(double? day) => day is { } known ? Calendar.At(sprintsAgo, known) : null;
    }

    /// <summary>Approved, merged and tested right after each other, as most items are.</summary>
    public WorkItem Finished(
        Sprint sprint,
        WorkItemType type,
        string title,
        int points,
        TeamMember owner,
        TeamMember reviewer,
        double pickedUp,
        double pullRequest,
        double approved,
        double done,
        double created = -0.5) =>
        Started(sprint, type, title, points, owner, pickedUp, reviewer, pullRequest, approved, approved + 0.05, approved + 0.1, done, created);

    public PullRequestReviewLog PullRequest(Sprint sprint, string title, TeamMember author, TeamMember? reviewer, double day, ReviewStatusType status, int comments, int useful, string summary)
    {
        var number = ++_pullRequestNumber;

        return Add(new PullRequestReviewLog
        {
            SprintId = sprint.Id,
            AuthorId = author.Id,
            ReviewerId = reviewer?.Id,
            PrNumber = $"{number}",
            PrTitle = title,
            PrUrl = $"https://example.com/{Team.Slug}/pull/{number}",
            TotalCommentsCount = comments,
            ActionableCommentsCount = useful,
            ReviewSummary = summary,
            ReviewStatus = status,
            CreatedAtUtc = Calendar.At(_sprintsAgo[sprint.Id], day)
        });
    }

    public Blocker Blocker(Sprint sprint, string title, string description, BlockerCategory category, TeamMember raisedBy, DateTime raised, double hoursLost, WorkItem? item = null, DateTime? resolved = null, string? solution = null) =>
        Add(new Blocker
        {
            SprintId = sprint.Id,
            Title = title,
            Description = description,
            Category = category,
            RaisedById = raisedBy.Id,
            WorkItemId = item?.Id,
            RaisedAtUtc = raised,
            CreatedAtUtc = raised,
            BlockedHours = hoursLost,
            ResolvedAtUtc = resolved,
            ResolutionNotes = solution,
            WasSlaBreachedOnResolution = resolved - raised > TimeSpan.FromHours(8)
        });

    /// <summary>What everybody said on one day, taken from the work they did.</summary>
    public void Standup(Sprint sprint, int day, int mood, params IEnumerable<TeamMember> people)
    {
        foreach (var (index, person) in people.Index())
        {
            var yesterday = WorkOf(person, sprint, day - 1);
            var today = WorkOf(person, sprint, day);

            Add(new DailyStandup
            {
                SprintId = sprint.Id,
                TeamMemberId = person.Id,
                StandupDate = Calendar.At(_sprintsAgo[sprint.Id], day + 0.05),
                YesterdaySummary = yesterday ?? "Helped with reviews and refined the next stories.",
                TodayPlan = today is null ? "Pick up the next item and help with reviews." : $"Continue: {today}",
                BlockersText = "None",
                MoodScore = Math.Clamp(mood + index % 2, 1, 5)
            });
        }
    }

    private string? WorkOf(TeamMember person, Sprint sprint, int day) => _work
        .Where(work => work.Sprint == sprint && work.Owner == person && work.PickedUp < day + 1 && (work.Done ?? double.MaxValue) >= day)
        .Select(work =>
            work.Done < day + 1 ? $"Finished {work.Item.Key}, {work.Item.Title}."
            : work.PullRequest is { } opened && opened < day + 1 ? $"Opened the pull request for {work.Item.Key}, {work.Item.Title}."
            : $"Worked on {work.Item.Key}, {work.Item.Title}.")
        .FirstOrDefault();

    private void AddPullRequest(WorkItem item, Sprint sprint, TeamMember author, TeamMember? reviewer)
    {
        var useful = 1 + item.StoryPoints / 2;
        var log = PullRequest(
            sprint, item.Title, author, reviewer, 1,
            item.PrMergedAtUtc is not null ? ReviewStatusType.Merged : item.PrApprovedAtUtc is not null ? ReviewStatusType.Approved : ReviewStatusType.InReview,
            useful + item.StoryPoints % 3,
            useful,
            $"Themes: {(item.StoryPoints >= 8 ? "TestCoverage, DesignAndDuplication" : ReviewThemes[_work.Count % ReviewThemes.Length])}");

        log.WorkItemId = item.Id;
        log.CreatedAtUtc = item.PrCreatedAtUtc!.Value;
        log.MergedAtUtc = item.PrMergedAtUtc;

        item.PrNumber = log.PrNumber;
        item.PrUrl = log.PrUrl;
        item.PrBranch = $"feature/{item.Key.ToLowerInvariant()}";
        item.PrReviewerId = reviewer?.Id;
    }
}
