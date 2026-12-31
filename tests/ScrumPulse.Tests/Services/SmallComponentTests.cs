namespace ScrumPulse.Tests.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.Api;
using ScrumPulse.Application.CQRS;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Mapping;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Domain.Events;
using ScrumPulse.Infrastructure;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Services;
using Xunit;

public class SmallComponentTests
{
    [Fact]
    public async Task DomainEvent_ReachesEveryHandlerEvenIfOneFails()
    {
        var received = new List<Guid>();
        var services = new ServiceCollection();
        services.AddSingleton<IDomainEventHandler<BlockerResolvedEvent>>(new Handler(_ => throw new InvalidOperationException()));
        services.AddSingleton<IDomainEventHandler<BlockerResolvedEvent>>(new Handler(resolved => received.Add(resolved.BlockerId)));
        var dispatcher = new DomainEventDispatcher(services.BuildServiceProvider(), NullLogger<DomainEventDispatcher>.Instance);
        var blockerId = Guid.NewGuid();

        await dispatcher.DispatchAsync(new BlockerResolvedEvent(blockerId, "VPN", "Fixed", 2, false));

        Assert.Equal([blockerId], received);
    }

    private sealed class Handler(Action<BlockerResolvedEvent> handle) : IDomainEventHandler<BlockerResolvedEvent>
    {
        public Task HandleAsync(BlockerResolvedEvent domainEvent, CancellationToken cancellationToken = default)
        {
            handle(domainEvent);
            return Task.CompletedTask;
        }
    }

    private sealed record FailingCommand : ICommand<bool>;

    private sealed class FailingHandler : ICommandHandler<FailingCommand, bool>
    {
        public async Task<bool> HandleAsync(FailingCommand command, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            throw new KeyNotFoundException("missing");
        }
    }

    [Fact]
    public async Task Mediator_PassesOnTheHandlersOwnException()
    {
        var services = new ServiceCollection().AddSingleton<ICommandHandler<FailingCommand, bool>, FailingHandler>();

        await Assert.ThrowsAsync<KeyNotFoundException>(() => new AppMediator(services.BuildServiceProvider()).SendAsync(new FailingCommand()));
    }

    [Theory]
    [InlineData("postgres://anna:p%40ss@db.example.com/app", "Host=db.example.com;Port=5432;Database=app;Username=anna;Password=p@ss")]
    [InlineData("postgresql://anna@db.example.com:6000/app", "Host=db.example.com;Port=6000;Database=app;Username=anna;Password=;")]
    [InlineData("Host=local;GSS Encryption Mode=Disable", "Host=local;GSS Encryption Mode=Disable")]
    [InlineData("Host=local;", "Host=local;GSS Encryption Mode=Disable;")]
    [InlineData("postgres://[broken", "postgres://[broken")]
    public void PostgresAddress_IsAcceptedInEitherForm(string configured, string expected)
    {
        Assert.StartsWith(expected, DependencyInjection.NormalizePostgresConnectionString(configured));
    }

    [Theory]
    [InlineData("Host=db", 40)]
    [InlineData("Host=db;Maximum Pool Size=12", 12)]
    public void ConnectionPool_LeavesRoomForASecondInstanceUnlessConfigured(string configured, int expected)
    {
        Assert.Equal(expected, new Npgsql.NpgsqlConnectionStringBuilder(DependencyInjection.NormalizePostgresConnectionString(configured)).MaxPoolSize);
    }

    [Theory]
    [InlineData("PostgreSql", "Npgsql.EntityFrameworkCore.PostgreSQL")]
    [InlineData(null, "Microsoft.EntityFrameworkCore.Sqlite")]
    public void DatabaseProvider_FollowsConfiguration(string? configured, string expected)
    {
        var settings = new Dictionary<string, string?> { ["DatabaseProvider"] = configured };
        if (configured != null) settings["ConnectionStrings:DefaultConnection"] = "Host=unused";
        var services = new ServiceCollection().AddLogging().AddInfrastructureServices(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());

        using var scope = services.BuildServiceProvider().CreateScope();
        Assert.Equal(expected, scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ProviderName);
    }

    [Fact]
    public void WebRoot_PrefersTheDeployedFolderThenALocalBuildThenAnEmptyOne()
    {
        var root = Directory.CreateTempSubdirectory("sp-webroot-").FullName;
        try
        {
            var content = Directory.CreateDirectory(Path.Combine(root, "app")).FullName;
            var working = Directory.CreateDirectory(Path.Combine(root, "repo")).FullName;
            Assert.Equal(Path.Combine(content, "wwwroot"), WebRootLocator.Find(content, working));

            var local = Directory.CreateDirectory(Path.Combine(working, "src", "ScrumPulse.UI", "dist", "scrum-pulse.ui", "browser")).FullName;
            File.WriteAllText(Path.Combine(local, "index.html"), string.Empty);
            Assert.Equal(local, WebRootLocator.Find(content, working));

            File.WriteAllText(Path.Combine(content, "wwwroot", "index.html"), string.Empty);
            Assert.Equal(Path.Combine(content, "wwwroot"), WebRootLocator.Find(content, working));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ExpiredIdempotencyKeys_AreRemovedInTheBackground()
    {
        using var store = new MemoryIdempotencyStore();
        await store.SaveResponseAsync("key", "value", TimeSpan.FromMilliseconds(1));
        using var service = new IdempotencyCleanupService(store, NullLogger<IdempotencyCleanupService>.Instance) { Interval = TimeSpan.FromMilliseconds(20) };

        await service.StartAsync(CancellationToken.None);
        for (var wait = 0; wait < 100 && store.Count > 0; wait++) await Task.Delay(20);
        await service.StopAsync(CancellationToken.None);

        Assert.Equal(0, store.Count);
    }

    [Theory]
    [InlineData(LeaveCategory.SickLeave, "Sick Leave")]
    [InlineData(LeaveCategory.CompensatoryOff, "Comp Off")]
    [InlineData(LeaveCategory.PublicHoliday, "Offshore Public Holiday")]
    [InlineData(LeaveCategory.PlannedTimeOff, "Privilege Leave")]
    public void LeaveType_IsReadable(LeaveCategory category, string expected)
    {
        Assert.Equal(expected, MappingExtensions.FormatLeaveType(category));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[]")]
    public void UnreadableQualityGates_FallBackToTheDefaults(string stored)
    {
        var team = new Team { DorChecklistJson = stored, DodChecklistJson = stored };

        Assert.Equal(MappingExtensions.DefaultDorCriteria, team.DorCriteria);
        Assert.Equal(MappingExtensions.DefaultDodCriteria, team.DodCriteria);
        Assert.Contains("dor-ac", new WorkItem { QualityGateResultsJson = stored }.QualityGateResults);
    }

    [Fact]
    public void RecordsWithoutTheirRelatedPeople_StillHaveALabel()
    {
        Assert.Equal("Member", new DailyStandup().ToDto().TeamMemberName);
        Assert.Equal("Member", new TeamLeave().ToDto(new HolidayCalendar([])).TeamMemberName);
        Assert.Equal("Member", new Monthly1on1Feedback().ToDto().TeamMemberName);
        Assert.Equal("Unknown", new PullRequestReviewLog().ToDto().AuthorName);
        Assert.Equal(("Teammate", "Teammate"), new KudosCard { ReactionEmojisJson = "null" }.ToDto() is var kudos ? (kudos.SenderName, kudos.ReceiverName) : default);
        Assert.Empty(new RetroCard { UpvoterMemberIdsJson = "null" }.ToDto().UpvoterMemberIds);
        Assert.Equal((null, null), new Blocker().ToDto() is var blocker ? (blocker.WorkItemKey, blocker.RaisedByName) : default);
    }

    [Theory]
    [InlineData("1", LeaveCategory.SickLeave)]
    [InlineData("sickleave", LeaveCategory.SickLeave)]
    [InlineData("99", LeaveCategory.PrivilegeLeave)]
    [InlineData("unknown", LeaveCategory.PrivilegeLeave)]
    public void StoredLeaveType_IsReadAsANumberOrAName(string stored, LeaveCategory expected)
    {
        Assert.Equal(expected, FromDatabase(nameof(TeamLeave.LeaveType), stored));
    }

    [Theory]
    [InlineData("2", LeaveSlotType.SecondHalf)]
    [InlineData("FirstHalf", LeaveSlotType.FirstHalf)]
    [InlineData("99", LeaveSlotType.FullDay)]
    [InlineData("unknown", LeaveSlotType.FullDay)]
    public void StoredLeaveSlot_IsReadAsANumberOrAName(string stored, LeaveSlotType expected)
    {
        Assert.Equal(expected, FromDatabase(nameof(TeamLeave.LeaveSlot), stored));
    }

    private static object? FromDatabase(string property, string stored)
    {
        using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase("model-only").Options);
        return dbContext.Model.FindEntityType(typeof(TeamLeave))!.FindProperty(property)!.GetValueConverter()!.ConvertFromProvider(stored);
    }

    [Fact]
    public async Task NewRecord_WithoutACreationTime_GetsOne()
    {
        using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"created-{Guid.NewGuid()}").Options);
        var kudos = new KudosCard { CreatedAtUtc = default };
        dbContext.Add(kudos);

        await dbContext.SaveChangesAsync();

        Assert.Equal(DateTime.UtcNow, kudos.CreatedAtUtc, TimeSpan.FromMinutes(1));
    }

    [Theory]
    [InlineData(typeof(UnauthorizedAccessException), "no", 403, "no")]
    [InlineData(typeof(TimeoutException), "slow", 504, "slow")]
    [InlineData(typeof(OperationCanceledException), "stopped", 499, "stopped")]
    [InlineData(typeof(KeyNotFoundException), "missing", 404, "missing")]
    [InlineData(typeof(InvalidOperationException), " ", 409, "An internal error occurred")]
    [InlineData(typeof(Exception), "Host=db;Password=x", 500, "An internal error occurred")]
    [InlineData(typeof(Exception), "Anything unexpected", 500, "An internal error occurred")]
    [InlineData(typeof(Microsoft.AspNetCore.Http.BadHttpRequestException), "Cut off", 400, "Cut off")]
    public async Task Failure_BecomesAStatusAndASafeMessage(Type type, string message, int expectedStatus, string expectedDetail)
    {
        var context = new Microsoft.AspNetCore.Http.DefaultHttpContext { Response = { Body = new MemoryStream() } };
        var middleware = new ScrumPulse.Api.Middleware.GlobalExceptionHandlerMiddleware(
            _ => throw (Exception)Activator.CreateInstance(type, message)!,
            NullLogger<ScrumPulse.Api.Middleware.GlobalExceptionHandlerMiddleware>.Instance,
            new Microsoft.Extensions.Hosting.Internal.HostingEnvironment { EnvironmentName = "Production" });

        await middleware.InvokeAsync(context);

        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.Equal(expectedStatus, context.Response.StatusCode);
        Assert.Contains($"\"detail\":\"{expectedDetail}", body);
        Assert.DoesNotContain("Password", body);
    }

    [Theory]
    [InlineData("", "Plan")]
    [InlineData("Done", " ")]
    public async Task StandupCorrection_NeedsBothAnswers(string yesterday, string today)
    {
        using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase("unused").Options);
        var request = new SubmitStandupRequest(Guid.NewGuid(), yesterday, today, null, 3, null);

        Assert.IsType<Invalid>((await new ScrumPulse.Application.CQRS.Standups.UpdateStandupCommandHandler(dbContext).HandleAsync(new(Guid.NewGuid(), request))).Value);
        Assert.IsType<Invalid>((await new ScrumPulse.Application.CQRS.Standups.SubmitStandupCommandHandler(dbContext).HandleAsync(new(request))).Value);
    }

    [Fact]
    public void StageDurations_UseTheSprintsWorkingDay()
    {
        var monday = new DateTime(2025, 1, 6, 0, 0, 0, DateTimeKind.Utc);
        var item = new WorkItem { Sprint = new Sprint { DailyWorkingHours = 4 }, CreatedAtUtc = monday };
        Assert.Null(item.PickupLatencyHours);

        item.PickedUpAtUtc = item.PrCreatedAtUtc = item.PrApprovedAtUtc = item.PrMergedAtUtc = item.QaStartedAtUtc = item.CompletedAtUtc = monday.AddDays(7);

        Assert.True(item.PickupLatencyHours < new WorkItem { CreatedAtUtc = monday, PickedUpAtUtc = monday.AddDays(7) }.PickupLatencyHours);
        Assert.All([item.DevCycleTimeHours, item.PrReviewLatencyHours, item.PrMergeLatencyHours, item.QaTestingLatencyHours, item.TotalCycleTimeHours], hours => Assert.Equal(0, hours));
    }

    [Theory]
    [InlineData(1, -1)]
    [InlineData(0, 365 * 4)]
    public void ImplausibleLeaveDates_CountAsOneDay(int startOffset, int endOffset)
    {
        var day = new DateTime(2025, 1, 6);

        Assert.Equal(1, new TeamLeave { StartDate = day.AddDays(startOffset), EndDate = day.AddDays(endOffset) }.TotalDays);
    }

    public static TheoryData<WorkItemStatus> Stages => [.. Enum.GetValues<WorkItemStatus>()];

    [Theory]
    [MemberData(nameof(Stages))]
    public void StageAge_UsesTheBestTimestampAvailable(WorkItemStatus status)
    {
        var created = DateTime.UtcNow.AddDays(-9);
        var item = new WorkItem { Status = status, CreatedAtUtc = created };
        Assert.Equal(created, item.StatusEnteredAtUtc);

        if (status == WorkItemStatus.Backlog) return;

        item.UpdatedAtUtc = created.AddDays(1);
        Assert.Equal(item.UpdatedAtUtc, item.StatusEnteredAtUtc);

        // The timestamp of the stage before, for boards that skip a stage.
        item.PickedUpAtUtc = item.PrCreatedAtUtc = item.PrApprovedAtUtc = item.PrMergedAtUtc = created.AddDays(2);
        if (status != WorkItemStatus.Done) Assert.Equal(created.AddDays(2), item.StatusEnteredAtUtc);

        item.QaStartedAtUtc = item.CompletedAtUtc = created.AddDays(3);
        item.PrMergedAtUtc = status == WorkItemStatus.InQa ? created.AddDays(2) : item.PrMergedAtUtc;
        if (status is WorkItemStatus.Done or WorkItemStatus.InQa) Assert.Equal(created.AddDays(3), item.StatusEnteredAtUtc);
        Assert.Equal(status == WorkItemStatus.Done, item.DaysInCurrentStatus == 0);
    }
}
