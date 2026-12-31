namespace ScrumPulse.Tests.Persistence;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Infrastructure.Persistence;
using Xunit;

public class DbInitializerTests
{
    [Fact]
    public async Task SeedAsync_DefaultPublicMode_LeavesRosterCleanForScrumMaster()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: $"ScrumPulse_CleanDb_{Guid.NewGuid()}")
            .Options;

        using var dbContext = new AppDbContext(options);

        await DbInitializer.SeedAsync(dbContext);

        // Team members are NOT seeded by default - squad starts clean for the Scrum Master
        Assert.False(await dbContext.TeamMembers.AnyAsync());
        Assert.False(await dbContext.WorkItems.AnyAsync());
        Assert.False(await dbContext.Blockers.AnyAsync());
    }

    [Fact]
    public async Task SeedAsync_InDefaultPublicMode_CleansUpLegacyDemoMembers()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: $"ScrumPulse_LegacyDb_{Guid.NewGuid()}")
            .Options;

        using var dbContext = new AppDbContext(options);

        dbContext.TeamMembers.AddRange(
            new ScrumPulse.Domain.Entities.TeamMember { Name = "Developer 1", Email = "dev1@scrumpulse.example", Role = ScrumPulse.Domain.Enums.RoleType.Developer },
            new ScrumPulse.Domain.Entities.TeamMember { Name = "QA Engineer", Email = "qa@scrumpulse.example", Role = ScrumPulse.Domain.Enums.RoleType.QaEngineer },
            new ScrumPulse.Domain.Entities.TeamMember { Name = "Alice (Real User)", Email = "alice@company.com", Role = ScrumPulse.Domain.Enums.RoleType.Developer }
        );
        await dbContext.SaveChangesAsync();

        await DbInitializer.SeedAsync(dbContext, seedDemoData: false);

        var remainingMembers = await dbContext.TeamMembers.ToListAsync();
        Assert.Single(remainingMembers);
        Assert.Equal("alice@company.com", remainingMembers[0].Email);
    }

    [Fact]
    public async Task SeedAsync_WithDemoDataFlag_PopulatesDemoSquadIdempotently()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: $"ScrumPulse_DemoDb_{Guid.NewGuid()}")
            .Options;

        using var dbContext = new AppDbContext(options);

        await DbInitializer.SeedAsync(dbContext, seedDemoData: true);

        Assert.True(await dbContext.TeamMembers.AnyAsync());
        var memberCount = await dbContext.TeamMembers.CountAsync();
        Assert.Equal(4, memberCount);

        await DbInitializer.SeedAsync(dbContext, seedDemoData: true);
        var memberCountAfterSecondSeed = await dbContext.TeamMembers.CountAsync();

        Assert.Equal(memberCount, memberCountAfterSecondSeed);
    }

    [Theory]
    [InlineData(" my-code ", "MY-CODE")]
    [InlineData("taken", null)]
    [InlineData(null, null)]
    public async Task PublishedJoinCode_NoLongerOpensAnOldSquad(string? configured, string? expected)
    {
        // In two parts, so that the code itself is not published again.
        var published = $"FIKA{100 + 23}";
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"ScrumPulse_JoinCode_{Guid.NewGuid()}").Options;
        using var dbContext = new AppDbContext(options);
        var old = new ScrumPulse.Domain.Entities.Team { Name = "Old", Slug = "old", JoinCode = published };
        var other = new ScrumPulse.Domain.Entities.Team { Name = "Other", Slug = "other", JoinCode = "TAKEN" };
        dbContext.Teams.AddRange(old, other);
        await dbContext.SaveChangesAsync();

        await DbInitializer.SeedAsync(dbContext, demoJoinCode: configured);

        Assert.NotEqual(published, old.JoinCode);
        Assert.Equal("TAKEN", other.JoinCode);
        if (expected is null) Assert.Equal(8, old.JoinCode.Length);
        else Assert.Equal(expected, old.JoinCode);
    }

    [Fact]
    public async Task SeedAsync_TidiesDataLeftByEarlierReleases()
    {
        using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"tidy-{Guid.NewGuid()}").Options);
        var retired = new ScrumPulse.Domain.Entities.Team { Id = Guid.NewGuid(), Name = "Core Engineering Squad", Slug = "core-engineering", IsActive = true };
        var other = new ScrumPulse.Domain.Entities.Team { Id = Guid.NewGuid(), Name = "Other", Slug = "other", IsActive = true };
        var main = new ScrumPulse.Domain.Entities.Team { Id = Guid.NewGuid(), Name = "Fikacoders", Slug = "fikacoders", IsActive = true };
        var member = new ScrumPulse.Domain.Entities.TeamMember { Name = "Anna (Developer)", Email = "anna@example.com", TeamId = retired.Id };
        dbContext.AddRange(retired, other, main, member);
        await dbContext.SaveChangesAsync();

        await DbInitializer.SeedAsync(dbContext);

        Assert.Equal(("Anna", (Guid?)main.Id), (member.Name, member.TeamId));
        Assert.DoesNotContain(await dbContext.Teams.ToListAsync(), team => team.Slug == "core-engineering");
    }

    [Fact]
    public async Task SeedAsync_RemovesPullRequestsThatEarlierReleasesInvented()
    {
        using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"links-{Guid.NewGuid()}").Options);
        static ScrumPulse.Domain.Entities.WorkItem Item(string number, string url) => new() { Key = "SP-1", Title = "x", TeamId = Guid.NewGuid(), PrNumber = number, PrUrl = url };
        var invented = Item("#101", "https://github.com/ScrumPulse/pulls/101");
        var onlyLinkInvented = Item("#7", "https://github.com/ScrumPulse/pulls/101");
        var real = Item("#101", "https://github.com/acme/shop/pull/101");
        dbContext.AddRange(invented, onlyLinkInvented, real);
        await dbContext.SaveChangesAsync();

        await DbInitializer.SeedAsync(dbContext);

        Assert.Equal((null, null), (invented.PrNumber, invented.PrUrl));
        Assert.Equal(("#7", null), (onlyLinkInvented.PrNumber, onlyLinkInvented.PrUrl));
        Assert.Equal(("#101", "https://github.com/acme/shop/pull/101"), (real.PrNumber, real.PrUrl));
    }

    [Fact]
    public async Task SeedAsync_RemovesAgreementsThatEarlierReleasesInvented()
    {
        using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"agreements-{Guid.NewGuid()}").Options);
        var invented = new ScrumPulse.Domain.Entities.Monthly1on1Feedback { ActionItems = "Maintain focus on DoD quality checks and architectural mentoring", NextMonthGoals = "Pass the exam" };
        var real = new ScrumPulse.Domain.Entities.Monthly1on1Feedback { ActionItems = "Pair twice a week", NextMonthGoals = "Lead architectural spike for distributed cloud streaming" };
        dbContext.AddRange(invented, real);
        await dbContext.SaveChangesAsync();

        await DbInitializer.SeedAsync(dbContext);

        Assert.Equal((string.Empty, "Pass the exam"), (invented.ActionItems, invented.NextMonthGoals));
        Assert.Equal(("Pair twice a week", string.Empty), (real.ActionItems, real.NextMonthGoals));
    }

    [Fact]
    public async Task SeedAsync_LeavesPeopleWithoutASquadAlone()
    {
        using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"pool-{Guid.NewGuid()}").Options);
        var member = new ScrumPulse.Domain.Entities.TeamMember { Name = "Anna", Email = "anna@example.com" };
        dbContext.AddRange(new ScrumPulse.Domain.Entities.Team { Name = "Fikacoders", Slug = "fikacoders", IsActive = true }, member);
        await dbContext.SaveChangesAsync();

        await DbInitializer.SeedAsync(dbContext);

        Assert.Null(member.TeamId);
    }

    [Fact]
    public async Task SeedAsync_WithDemoData_RestoresDemoMembersRemovedEarlier()
    {
        using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"restore-{Guid.NewGuid()}").Options);
        await DbInitializer.SeedAsync(dbContext, seedDemoData: true);
        await DbInitializer.SeedAsync(dbContext, seedDemoData: false);
        Assert.Empty(await dbContext.TeamMembers.ToListAsync());

        await DbInitializer.SeedAsync(dbContext, seedDemoData: true);

        Assert.Equal(4, await dbContext.TeamMembers.CountAsync(member => member.IsActive));
    }

    [Fact]
    public async Task RestartingWithDemoData_AddsNothingToSquadsThatAlreadyExist()
    {
        // Same as at startup: the squad filter is on, and nobody is signed in.
        using var dbContext = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"restart-{Guid.NewGuid()}").Options,
            new ScrumPulse.Infrastructure.Services.TenantContext());

        await DbInitializer.SeedAsync(dbContext, seedDemoData: true);
        await DbInitializer.SeedAsync(dbContext, seedDemoData: true);

        Assert.Single(await dbContext.Sprints.IgnoreQueryFilters().ToListAsync());
        Assert.Equal(4, await dbContext.TeamMembers.IgnoreQueryFilters().CountAsync());
    }
}
