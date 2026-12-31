namespace ScrumPulse.Tests.Integration;

using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.Application.Integration;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Persistence;
using Xunit;

/// <summary>Pull requests arriving from Azure DevOps or a CSV file.</summary>
public sealed class PullRequestImportTests : IDisposable
{
    private static readonly DateTime Today = DateTime.UtcNow.Date;

    private readonly AppDbContext _dbContext = new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"pr-import-{Guid.NewGuid()}").Options);
    private readonly StubBoard _board = new();
    private readonly PullRequestSyncService _service;
    private readonly TeamMember _anna = new() { Id = Guid.NewGuid(), Name = "Anna Berg", Email = "anna@example.com" };
    private readonly TeamMember _bob = new() { Id = Guid.NewGuid(), Name = "Bob" };
    private readonly Sprint _past = new() { Id = Guid.NewGuid(), Name = "Past", StartDate = Today.AddDays(-30), EndDate = Today.AddDays(-17), IsActive = false };
    private readonly Sprint _current = new() { Id = Guid.NewGuid(), Name = "Current", StartDate = Today.AddDays(-7), EndDate = Today.AddDays(6), IsActive = true };

    public PullRequestImportTests()
    {
        _service = new PullRequestSyncService(_dbContext, _board, TimeProvider.System, NullLogger<PullRequestSyncService>.Instance);
        _dbContext.AddRange(_anna, _bob, _past, _current);
        _dbContext.SaveChanges();
    }

    public void Dispose() => _dbContext.Dispose();

    private void Connect(bool enabled = true, string? credential = "stored", ContentSensitivityPolicy policy = ContentSensitivityPolicy.MetricsOnly)
    {
        _dbContext.BoardConnections.Add(new BoardConnection { IsEnabled = enabled, EncryptedCredential = credential, ContentPolicy = policy });
        _dbContext.SaveChanges();
    }

    private static ImportedPullRequest PullRequest(
        string number, string? author, string? authorName = null, string? reviewer = null, string status = "active", DateTime? created = null, DateTime? closed = null) =>
        new(number, number, $"Title {number}", $"https://example.com/{number}", author, authorName, reviewer, null, created ?? Today, closed, status, 4, 2, "Summary", []);

    // From Azure DevOps

    [Theory]
    [InlineData(false, "stored", "turned off")]
    [InlineData(true, null, "No access token")]
    public async Task Sync_ExplainsWhyNothingWasFetched(bool enabled, string? credential, string expected)
    {
        Connect(enabled, credential);

        var result = await _service.SyncFromAzureDevOpsAsync();

        Assert.Equal(0, result.ImportedCount);
        Assert.Contains(expected, Assert.Single(result.Warnings));
    }

    [Fact]
    public async Task Sync_ReportsAnUnreachableBoard()
    {
        Connect();
        _board.Failure = new HttpRequestException("secret host name");

        var warning = Assert.Single((await _service.SyncFromAzureDevOpsAsync()).Warnings);

        Assert.Contains("Could not reach Azure DevOps", warning);
        Assert.DoesNotContain("secret", warning);
    }

    [Fact]
    public async Task Sync_PassesCancellationOn()
    {
        Connect();
        _board.Failure = new OperationCanceledException();

        await Assert.ThrowsAsync<OperationCanceledException>(() => _service.SyncFromAzureDevOpsAsync());
    }

    [Fact]
    public async Task Sync_FilesEachPullRequestUnderItsAuthorAndSprint()
    {
        Connect();
        _board.PullRequests =
        [
            PullRequest("#1", "ANNA@example.com", reviewer: "Bob", status: "completed", created: Today.AddDays(-25), closed: Today.AddDays(-20)),
            PullRequest("#2", null, "Anna Berg", status: "abandoned"),
            PullRequest("#3", "Bob", status: "rejected", created: Today.AddDays(-200)),
            PullRequest("#4", null, "Bob (Contractor)", status: "completed"),
            PullRequest("#5", "eve@example.com", "Eve"),
            PullRequest("#6", "eve@example.com"),
            PullRequest("#7", null),
            PullRequest("#8", "Bob", status: " ")
        ];

        var result = await _service.SyncFromAzureDevOpsAsync();

        Assert.Equal(5, result.CreatedCount);
        Assert.Equal(["Eve", "eve@example.com", "Unknown Developer"], result.UnmatchedAuthors);
        Assert.StartsWith("3 author(s)", Assert.Single(result.Warnings));

        var logs = await _dbContext.PullRequestReviewLogs.ToDictionaryAsync(log => log.PrNumber);
        Assert.Equal((_anna.Id, (Guid?)_bob.Id, (Guid?)_past.Id, ReviewStatusType.Merged, (DateTime?)Today.AddDays(-20)),
            (logs["#1"].AuthorId, logs["#1"].ReviewerId, logs["#1"].SprintId, logs["#1"].ReviewStatus, logs["#1"].MergedAtUtc));
        Assert.Equal((_anna.Id, (Guid?)null, ReviewStatusType.Closed, (DateTime?)null),
            (logs["#2"].AuthorId, logs["#2"].ReviewerId, logs["#2"].ReviewStatus, logs["#2"].MergedAtUtc));
        Assert.Equal((_bob.Id, (Guid?)null, ReviewStatusType.ChangesRequested), (logs["#3"].AuthorId, logs["#3"].SprintId, logs["#3"].ReviewStatus));
        Assert.Equal(_bob.Id, logs["#4"].AuthorId);
        Assert.NotNull(logs["#4"].MergedAtUtc);
        Assert.Equal(ReviewStatusType.Approved, logs["#8"].ReviewStatus);
    }

    [Fact]
    public async Task Sync_RefreshesAPullRequestItAlreadyKnows()
    {
        Connect();
        var known = new PullRequestReviewLog { AuthorId = _anna.Id, PrNumber = "#1", PrTitle = "Old", SprintId = _past.Id };
        var unassigned = new PullRequestReviewLog { AuthorId = _anna.Id, PrNumber = "#2", PrTitle = "Old" };
        _dbContext.AddRange(known, unassigned);
        await _dbContext.SaveChangesAsync();
        _board.PullRequests =
        [
            PullRequest("#1", "anna@example.com", reviewer: "Bob", status: "completed", created: Today.AddDays(-200), closed: Today),
            PullRequest("#2", "anna@example.com", status: "completed")
        ];

        var result = await _service.SyncFromAzureDevOpsAsync();

        Assert.Equal((0, 2), (result.CreatedCount, result.UpdatedCount));
        Assert.Equal(("Pull request #1", (Guid?)_bob.Id, (Guid?)_past.Id, (DateTime?)Today), (known.PrTitle, known.ReviewerId, known.SprintId, known.MergedAtUtc));
        Assert.Equal((Guid?)_current.Id, unassigned.SprintId);
        Assert.NotNull(unassigned.MergedAtUtc);
    }

    [Fact]
    public async Task Sync_MovesAPullRequestToTheSprintItWasRaisedIn()
    {
        Connect();
        var filedByMergeDate = new PullRequestReviewLog { AuthorId = _anna.Id, PrNumber = "#1", SprintId = _current.Id };
        _dbContext.Add(filedByMergeDate);
        await _dbContext.SaveChangesAsync();
        _board.PullRequests = [PullRequest("#1", "anna@example.com", status: "completed", created: Today.AddDays(-20), closed: Today)];

        await _service.SyncFromAzureDevOpsAsync();

        Assert.Equal(_past.Id, filedByMergeDate.SprintId);
    }

    [Fact]
    public async Task Sync_RemovesTheTitleAndLinkStoredEarlier()
    {
        Connect();
        var known = new PullRequestReviewLog { AuthorId = _anna.Id, PrNumber = "#1", PrTitle = "Contoso payroll", PrUrl = "https://example.com/#1" };
        _dbContext.Add(known);
        await _dbContext.SaveChangesAsync();
        _board.PullRequests = [PullRequest("#1", "anna@example.com"), PullRequest("#2", "anna@example.com")];

        await _service.SyncFromAzureDevOpsAsync();

        Assert.Equal(("Pull request #1", string.Empty), (known.PrTitle, known.PrUrl));
        var added = await _dbContext.PullRequestReviewLogs.SingleAsync(log => log.PrNumber == "#2");
        Assert.Equal(("Pull request #2", string.Empty), (added.PrTitle, added.PrUrl));
    }

    [Theory]
    [InlineData(ContentSensitivityPolicy.RedactedTitles)]
    [InlineData(ContentSensitivityPolicy.RedactedTitlesAndDescriptions)]
    public async Task Sync_KeepsACleanedTitleAndTheLinkWhenTheSquadAllowsIt(ContentSensitivityPolicy policy)
    {
        Connect(policy: policy);
        _board.PullRequests = [PullRequest("#1", "anna@example.com") with { Title = "Fix login for eve@example.com" }];

        await _service.SyncFromAzureDevOpsAsync();

        var log = await _dbContext.PullRequestReviewLogs.SingleAsync();
        Assert.Equal(("Fix login for [redacted]", "https://example.com/#1"), (log.PrTitle, log.PrUrl));
    }

    // From a CSV file

    private const string ReadableCsv = """
        PR,Title,Author,URL,Review Summary
        1,Contoso payroll,Anna Berg,https://example.com/1,Ask eve@example.com about the Contoso data model first
        2,New one,Anna Berg,https://example.com/2,
        """;

    [Theory]
    [InlineData(null)]
    [InlineData(ContentSensitivityPolicy.MetricsOnly)]
    [InlineData((ContentSensitivityPolicy)99)]
    public async Task Import_StoresNothingReadableUnlessTheSquadAllowsIt(ContentSensitivityPolicy? policy)
    {
        if (policy is { } chosen) Connect(policy: chosen);
        _dbContext.Add(new PullRequestReviewLog { AuthorId = _anna.Id, PrNumber = "#1", PrTitle = "Contoso payroll", PrUrl = "https://example.com/1", ReviewSummary = "Contoso" });
        await _dbContext.SaveChangesAsync();

        await _service.ImportFromCsvAsync(ReadableCsv);

        var logs = await _dbContext.PullRequestReviewLogs.OrderBy(log => log.PrNumber).ToListAsync();
        Assert.Equal(["Pull request #1", "Pull request #2"], logs.Select(log => log.PrTitle));
        Assert.All(logs, log => Assert.Equal((string.Empty, string.Empty), (log.PrUrl, log.ReviewSummary)));
    }

    [Fact]
    public async Task Import_LeavesOutALinkThatIsNotAWebAddress()
    {
        Connect(policy: ContentSensitivityPolicy.RedactedTitles);

        await _service.ImportFromCsvAsync("PR,Title,Author,URL\n1,One,Anna Berg,javascript:alert(1)\n");

        Assert.Equal(string.Empty, (await _dbContext.PullRequestReviewLogs.SingleAsync()).PrUrl);
    }

    [Fact]
    public async Task Import_CleansTheSummaryWhenTheSquadKeepsTitles()
    {
        Connect(policy: ContentSensitivityPolicy.RedactedTitles);

        await _service.ImportFromCsvAsync(ReadableCsv);

        var log = await _dbContext.PullRequestReviewLogs.SingleAsync(log => log.PrNumber == "#1");
        Assert.Equal(("Contoso payroll", "https://example.com/1", "Ask [redacted] about the Contoso data model first"), (log.PrTitle, log.PrUrl, log.ReviewSummary));
    }

    [Fact]
    public async Task Import_FindsTheSprintByNameThenDateThenActiveSprint()
    {
        var csv = $"""
            PR,Title,Author,Sprint,Created Date,Status
            1,By name,Anna Berg,past,,changes requested
            2,By date,Anna Berg,Unknown,{Today.AddDays(-20):yyyy-MM-dd},closed
            3,Fallback,Anna Berg,,2001-01-01,merged
            4,No date,Anna Berg,,,merged
            5,Outsider,Eve,,,merged
            """;

        var result = await _service.ImportFromCsvAsync(csv);

        Assert.Equal((4, "Eve"), (result.CreatedCount, Assert.Single(result.UnmatchedAuthors)));
        Assert.Contains(result.Warnings, warning => warning.StartsWith("1 author(s)", StringComparison.Ordinal));
        var logs = await _dbContext.PullRequestReviewLogs.OrderBy(log => log.PrNumber).ToListAsync();
        Assert.Equal([_past.Id, _past.Id, _current.Id, _current.Id], logs.Select(log => log.SprintId!.Value));
        Assert.Equal([null, null, new DateTime(2001, 1, 1)], logs.Take(3).Select(log => log.MergedAtUtc));
        Assert.NotNull(logs[3].MergedAtUtc);
    }

    [Fact]
    public async Task Import_MatchesInitialsOnlyWithTheSameInitials()
    {
        var evelyn = new TeamMember { Name = "J.E. Stone" };
        var initials = new TeamMember { Name = "E.S." };
        _dbContext.AddRange(evelyn, initials);
        await _dbContext.SaveChangesAsync();

        var result = await _service.ImportFromCsvAsync("PR,Author\n1,E.\n2,E.S.\n3,E.S.2\n");

        Assert.Equal(["E.", "E.S.2"], result.UnmatchedAuthors);
        Assert.Equal(initials.Id, (await _dbContext.PullRequestReviewLogs.SingleAsync()).AuthorId);
    }

    [Fact]
    public async Task Import_UpdatesWithoutLosingAMergeDate()
    {
        var merged = new PullRequestReviewLog { AuthorId = _anna.Id, PrNumber = "#1", MergedAtUtc = Today.AddDays(-3), SprintId = _past.Id };
        var open = new PullRequestReviewLog { AuthorId = _anna.Id, PrNumber = "#2" };
        _dbContext.AddRange(merged, open);
        await _dbContext.SaveChangesAsync();

        var result = await _service.ImportFromCsvAsync("PR,Title,Author,Reviewer,Status\n1,One,Anna Berg,Bob,Merged\n2,Two,Anna Berg,,Merged\n");

        Assert.Equal((0, 2), (result.CreatedCount, result.UpdatedCount));
        Assert.Equal((Today.AddDays(-3), (Guid?)_past.Id, (Guid?)_bob.Id), (merged.MergedAtUtc!.Value, merged.SprintId, merged.ReviewerId));
        Assert.Equal(((Guid?)_current.Id, (Guid?)null), (open.SprintId, open.ReviewerId));
        Assert.NotNull(open.MergedAtUtc);
    }

    [Fact]
    public async Task Import_OfAnUnusableFile_ChangesNothing()
    {
        var result = await _service.ImportFromCsvAsync("PR,Title,Author\n");

        Assert.Equal(0, result.ImportedCount);
        Assert.Contains("no data rows", Assert.Single(result.Warnings));
    }

    // Reading the file

    [Fact]
    public void Parser_FillsInWhatARowLeavesOut()
    {
        var result = PullRequestExportParser.Parse(
            "\uFEFFPR,Title,Author,Status,Comments,Actionable\r\n" +
            ",\"Say \"\"hi\"\"\",Anna,,x,x\r\n" +
            "#9,,Anna,Merged,-4,3\r\n" +
            ",,,,,\r\n" +
            "\r\n" +
            "10,Short row");

        Assert.Equal(["#1", "#9", "#10"], result.Items.Select(item => item.PrNumber));
        Assert.Equal(["Say \"hi\"", "Pull Request #9", "Short row"], result.Items.Select(item => item.Title));
        Assert.Equal(["Approved", "Merged", "Approved"], result.Items.Select(item => item.ReviewStatus));
        Assert.All(result.Items, item => Assert.Equal((0, 0), (item.TotalCommentsCount, item.ActionableCommentsCount)));
        Assert.Contains("Row 4 skipped", Assert.Single(result.Warnings));
    }

    [Fact]
    public void Parser_AcceptsAFileWithOnlyTitlesOrOnlyAuthors()
    {
        Assert.Equal((string.Empty, "#1", "Approved"), PullRequestExportParser.Parse("Title\nFix login").Items
            .Select(item => (item.Author, item.PrNumber, item.ReviewStatus)).Single());
        Assert.Equal("Pull Request #1", Assert.Single(PullRequestExportParser.Parse("Author\nAnna").Items).Title);
    }

    [Fact]
    public void Parser_RecognisesLongerColumnNames()
    {
        var item = Assert.Single(PullRequestExportParser.Parse("Git.Title,,Main Author Name\nFix login,,Anna").Items);

        Assert.Equal(("Fix login", "Anna"), (item.Title, item.Author));
    }

    [Fact]
    public void Parser_StopsAtTheRowLimit()
    {
        var csv = new StringBuilder("Title\n");
        for (var row = 0; row <= PullRequestExportParser.MaximumRowCount; row++) csv.Append(CultureInfo.InvariantCulture, $"PR {row}\n");

        var result = PullRequestExportParser.Parse(csv.ToString());

        Assert.Equal(PullRequestExportParser.MaximumRowCount, result.Items.Count);
        Assert.Contains("only the first", Assert.Single(result.Warnings));
    }

    private sealed class StubBoard : IBoardSyncClient
    {
        public IReadOnlyList<ImportedPullRequest> PullRequests { get; set; } = [];

        public Exception? Failure { get; set; }

        public Task<string?> TestConnectionAsync(BoardConnection connection, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<ImportedWorkItem>> FetchWorkItemsAsync(BoardConnection connection, IReadOnlyCollection<string> rosterIdentities, DateTime? changedSince, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<ImportedPullRequest>> FetchPullRequestsAsync(BoardConnection connection, IReadOnlyCollection<string> rosterIdentities, CancellationToken cancellationToken = default) =>
            Failure is null ? Task.FromResult(PullRequests) : Task.FromException<IReadOnlyList<ImportedPullRequest>>(Failure);
    }
}

/// <summary>Less common shapes of an Azure DevOps query export.</summary>
public class BoardExportEdgeCaseTests
{
    private static BoardExportParseResult Parse(string csv) =>
        BoardExportParser.Parse(csv, BoardStateMapping.FromJson(null), ContentSensitivityPolicy.RedactedTitles);

    [Fact]
    public void ExportWithoutAStateColumn_ImportsToTheBacklogAndSaysSo()
    {
        var result = Parse("ID,Title\n1,Login");

        Assert.Equal(WorkItemStatus.Backlog, Assert.Single(result.Items).Status);
        Assert.Contains(result.Warnings, warning => warning.Contains("No State column", StringComparison.Ordinal));
    }

    [Fact]
    public void ExportWithoutATitle_FallsBackToTheReference()
    {
        Assert.Equal("AB#1", Assert.Single(Parse("ID,State\n1,Active").Items).Title);
    }

    [Theory]
    [InlineData("Bug", WorkItemType.Bug)]
    [InlineData("Issue", WorkItemType.Bug)]
    [InlineData("Task", WorkItemType.TaskPbi)]
    [InlineData("Epic", WorkItemType.UserStory)]
    [InlineData("Product Backlog Item", WorkItemType.UserStory)]
    [InlineData("Something else", WorkItemType.UserStory)]
    [InlineData("", WorkItemType.UserStory)]
    public void WorkItemType_FollowsTheBoard(string exported, WorkItemType expected)
    {
        Assert.Equal(expected, Assert.Single(Parse($"ID,Work Item Type\n1,{exported}").Items).Type);
    }

    [Fact]
    public void QualifiedColumnNames_AreRecognised()
    {
        Assert.Equal(5, Assert.Single(Parse("ID,Microsoft.VSTS.Scheduling.Story Points\n1,5").Items).StoryPoints);
    }

    [Theory]
    [InlineData("nl-NL", "31-12-2025", 2025)]
    [InlineData("nl-NL", "not a date", null)]
    public void Dates_AreReadInTheServerCultureWhenNotInvariant(string culture, string exported, int? expectedYear)
    {
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            var completed = Assert.Single(Parse($"ID,State,Closed Date\n1,Closed,{exported}").Items).Timeline.CompletedAtUtc;
            Assert.Equal(expectedYear, completed?.Year);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Theory]
    [InlineData("<br>")]
    [InlineData("")]
    [InlineData(null)]
    public void TitleWithNothingReadable_IsLeftOut(string? title)
    {
        Assert.Null(SensitiveContentRedactor.Redact(title));
    }

    [Fact]
    public void RecurringReviewThemes_AreNamedInTheCoachingSignals()
    {
        var expected = new Dictionary<string, string>
        {
            ["This is vulnerable to SQL injection"] = "Security",
            ["Needs a null check before dereferencing"] = "Error handling and edge cases",
            ["No unit test covers this branch"] = "Test coverage",
            ["This is an N+1 query"] = "Performance",
            ["Duplicated from the other service, extract it"] = "Design and duplication",
            ["Typo in the variable name"] = "Naming and readability",
            ["Please update the documentation"] = "Documentation",
            ["Why is this needed?"] = "Clarifying questions"
        };

        foreach (var (comment, theme) in expected)
        {
            var report = ReviewCommentAnalyser.Analyse([.. Enumerable.Range(1, 6).Select(pullRequest => new ReviewComment(pullRequest, comment, IsFromRosterMember: true))]);

            Assert.Contains(report.CoachingSignals, signal => signal.Contains(theme, StringComparison.OrdinalIgnoreCase));
            Assert.InRange(report.ActionableRatio, 0, 1);
        }

        Assert.Equal(0, ReviewInsightReport.Empty.ActionableRatio);
    }

    [Fact]
    public void VeryLargeExport_IsCutOffWithAWarning()
    {
        var csv = new StringBuilder("ID,State\n");
        for (var row = 1; row <= BoardExportParser.MaximumRowCount + 1; row++) csv.Append(CultureInfo.InvariantCulture, $"{row},Active\n");

        var result = Parse(csv.ToString());

        Assert.Equal(BoardExportParser.MaximumRowCount, result.Items.Count);
        Assert.Contains(result.Warnings, warning => warning.Contains("the rest were ignored", StringComparison.Ordinal));
    }
}
