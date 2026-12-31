namespace ScrumPulse.Tests.Integration;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Demo;
using ScrumPulse.Infrastructure.Persistence;
using Xunit;

public sealed class DemoSandboxesTests
{
    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        private readonly List<Action> _timers = [];

        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _timers.Add(() => callback(state));
            return new NoTimer();
        }

        public void Tick() => _timers.ForEach(timer => timer());

        private sealed class NoTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private static readonly DateTimeOffset Thursday = new(2026, 12, 31, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ADemo_EndsWhenNobodyUsesIt()
    {
        var clock = new Clock(Thursday);
        using var sandboxes = new DemoSandboxes(clock);
        var (used, forgotten) = (await sandboxes.CreateAsync(), await sandboxes.CreateAsync());

        clock.Now += TimeSpan.FromHours(2);
        Assert.Same(used, sandboxes.Find(used.Id));
        clock.Now += TimeSpan.FromHours(2);
        clock.Tick();

        Assert.NotNull(sandboxes.Find(used.Id));
        Assert.Null(sandboxes.Find(forgotten.Id));
        clock.Now += DemoSandboxes.IdleTime + TimeSpan.FromMinutes(1);
        Assert.Null(sandboxes.Find(used.Id));
        Assert.Null(sandboxes.Find("made up"));
    }

    [Fact]
    public async Task TheOldestDemo_MakesRoomForANewOne()
    {
        var clock = new Clock(Thursday);
        using var sandboxes = new DemoSandboxes(clock);
        var first = await sandboxes.CreateAsync();

        for (var count = 0; count < DemoSandboxes.MaximumCount; count++)
        {
            clock.Now += TimeSpan.FromSeconds(1);
            await sandboxes.CreateAsync();
        }

        Assert.Null(sandboxes.Find(first.Id));
    }

    [Fact]
    public async Task ADemo_IsReadyBeforeSomebodyAsks()
    {
        using var sandboxes = new DemoSandboxes(new Clock(Thursday));

        for (var visitor = 0; visitor < 2; visitor++)
        {
            await sandboxes.PrepareAsync();
            Assert.True(sandboxes.CreateAsync().IsCompletedSuccessfully);
        }
    }

    [Fact]
    public async Task VisitorsAtTheSameTime_GetADemoEach()
    {
        using var sandboxes = new DemoSandboxes(new Clock(Thursday));
        using var gone = new CancellationTokenSource();
        var left = sandboxes.CreateAsync(gone.Token);
        await gone.CancelAsync();

        var opened = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => sandboxes.CreateAsync()));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => left);
        Assert.Equal(4, opened.Select(sandbox => sandbox.Id).Distinct().Count());
        Assert.All(opened, sandbox => Assert.Same(sandbox, sandboxes.Find(sandbox.Id)));
    }

    [Fact]
    public async Task ADemoPreparedYesterday_IsBuiltAgain()
    {
        var clock = new Clock(Thursday);
        using var sandboxes = new DemoSandboxes(clock);
        await sandboxes.PrepareAsync();

        clock.Now = Thursday.AddDays(1);
        var options = new DbContextOptionsBuilder<AppDbContext>();
        (await sandboxes.CreateAsync()).Configure(options);
        await using var dbContext = new AppDbContext(options.Options);

        var sprint = await dbContext.Sprints.SingleAsync(candidate => candidate.Name == "Sprint 24");
        Assert.Equal(7, WorkingHoursCalculator.CountWorkingDays(sprint.StartDate, clock.Now.UtcDateTime));
    }

    [Fact]
    public async Task ADemo_CannotFillTheMemoryOfTheServer()
    {
        using var sandboxes = new DemoSandboxes(new Clock(Thursday));
        var sandbox = await sandboxes.CreateAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>();
        sandbox.Configure(options);
        await using var dbContext = new AppDbContext(options.Options);

        (await dbContext.WorkItems.FirstAsync()).Description = new string('x', 5_000_000);

        await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
    }

    /// <summary>On every weekday, at the start and at the end of a day.</summary>
    [Fact]
    public async Task TheStory_IsTheSameWheneverItIsTold()
    {
        for (var day = 0; day < 7; day++)
        {
            var now = Thursday.AddDays(day).AddHours(day % 2 == 0 ? -9 : 12).UtcDateTime;
            using var sandbox = await DemoSandbox.CreateAsync($"test-{day}", now, CancellationToken.None);
            var options = new DbContextOptionsBuilder<AppDbContext>();
            sandbox.Configure(options);
            await using var dbContext = new AppDbContext(options.Options);

            var sprint = await dbContext.Sprints.SingleAsync(candidate => candidate.Name == "Sprint 24");
            var items = await dbContext.WorkItems.Where(item => item.SprintId == sprint.Id).ToListAsync();

            Assert.True(sprint.EndDate.Date > now.Date);
            Assert.Equal(7, WorkingHoursCalculator.CountWorkingDays(sprint.StartDate, now));
            Assert.Equal(Enum.GetValues<WorkItemStatus>(), items.Select(item => item.Status).Distinct().Order());
            Assert.DoesNotContain(await dbContext.WorkItems.ToListAsync(), item => item.CreatedAtUtc > now || item.CompletedAtUtc > now || item.PickedUpAtUtc < item.CreatedAtUtc);
        }
    }
}
