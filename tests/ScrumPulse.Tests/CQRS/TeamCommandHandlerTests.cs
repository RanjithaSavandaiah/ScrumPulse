namespace ScrumPulse.Tests.CQRS;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Domain.Common;
using ScrumPulse.Application.CQRS.Teams;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Infrastructure.Persistence;
using Xunit;

public class TeamCommandHandlerTests
{
    private static AppDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task GetTeamsQueryHandler_ReturnsOnlyActiveTeams()
    {
        using var dbContext = CreateInMemoryDbContext();
        dbContext.Teams.AddRange(
            new Team { Name = "Alpha Squad", Slug = "alpha-squad", JoinCode = "ALPH01", IsActive = true },
            new Team { Name = "Beta Squad", Slug = "beta-squad", JoinCode = "BETA01", IsActive = true },
            new Team { Name = "Archived Squad", Slug = "archived-squad", JoinCode = "ARCH01", IsActive = false }
        );
        await dbContext.SaveChangesAsync();

        var handler = new GetTeamsQueryHandler(dbContext);
        var result = (await handler.HandleAsync(new GetTeamsQuery())).ToList();

        Assert.Equal(2, result.Count);
        Assert.Contains(result, team => team.Name == "Alpha Squad");
        Assert.Contains(result, team => team.Name == "Beta Squad");
        Assert.DoesNotContain(result, team => team.Name == "Archived Squad");
    }

    [Fact]
    public async Task GetTeamByIdQueryHandler_ReturnsTeam_WhenExists()
    {
        using var dbContext = CreateInMemoryDbContext();
        var team = new Team { Name = "Falcon Squad", Slug = "falcon-squad", JoinCode = "FALC01", IsActive = true };
        dbContext.Teams.Add(team);
        await dbContext.SaveChangesAsync();

        var handler = new GetTeamByIdQueryHandler(dbContext);
        var result = await handler.HandleAsync(new GetTeamByIdQuery(team.Id));

        Assert.NotNull(result);
        Assert.Equal("Falcon Squad", result.Name);
    }

    [Fact]
    public async Task GetTeamByIdQueryHandler_ReturnsNull_WhenNotFound()
    {
        using var dbContext = CreateInMemoryDbContext();
        var handler = new GetTeamByIdQueryHandler(dbContext);
        var result = await handler.HandleAsync(new GetTeamByIdQuery(Guid.NewGuid()));

        Assert.Null(result);
    }

    [Fact]
    public async Task CreateTeamCommandHandler_Success_GeneratesSlugAndJoinCode()
    {
        using var dbContext = CreateInMemoryDbContext();
        var handler = new CreateTeamCommandHandler(dbContext);

        var request = new CreateTeamRequest("Titan Squad", "Heavy engineering squad");
        var result = await handler.HandleAsync(new CreateTeamCommand(request));

        var teamDto = Assert.IsType<TeamDto>(result.Value);
        Assert.Equal("Titan Squad", teamDto.Name);
        Assert.Equal("titan-squad", teamDto.Slug);
        Assert.Equal(8, teamDto.JoinCode.Length);
        Assert.True(teamDto.IsActive);
    }

    [Fact]
    public async Task CreateTeamCommandHandler_DuplicateName_ReturnsConflict()
    {
        using var dbContext = CreateInMemoryDbContext();
        var handler = new CreateTeamCommandHandler(dbContext);

        await handler.HandleAsync(new CreateTeamCommand(new CreateTeamRequest("Omega Squad", "First squad")));
        var duplicateResult = await handler.HandleAsync(new CreateTeamCommand(new CreateTeamRequest("  omega squad  ", "Duplicate")));

        var failure = Assert.IsType<AlreadyExists>(duplicateResult.Value);
        Assert.Contains("already exists", failure.Message);
    }

    [Fact]
    public async Task CreateTeamCommandHandler_DuplicateSlug_AppendsNumericSuffix()
    {
        using var dbContext = CreateInMemoryDbContext();
        dbContext.Teams.Add(new Team { Name = "Apex Core", Slug = "apex", JoinCode = "APEX01", IsActive = true });
        await dbContext.SaveChangesAsync();

        var handler = new CreateTeamCommandHandler(dbContext);
        var result = await handler.HandleAsync(new CreateTeamCommand(new CreateTeamRequest("Apex Advanced", "Second apex", "apex")));

        var teamDto = Assert.IsType<TeamDto>(result.Value);
        Assert.StartsWith("apex-", teamDto.Slug);
    }

    [Fact]
    public async Task JoinTeamCommandHandler_Success_ReturnsTeam()
    {
        using var dbContext = CreateInMemoryDbContext();
        var team = new Team { Name = "Delta Squad", Slug = "delta-squad", JoinCode = "DELT01", IsActive = true };
        dbContext.Teams.Add(team);
        await dbContext.SaveChangesAsync();

        var handler = new JoinTeamCommandHandler(dbContext);
        var result = await handler.HandleAsync(new JoinTeamCommand(new JoinTeamRequest("delt01")));

        var teamDto = Assert.IsType<TeamDto>(result.Value);
        Assert.Equal(team.Id, teamDto.Id);
    }

    [Fact]
    public async Task JoinTeamCommandHandler_NotFound_ReturnsFailure()
    {
        using var dbContext = CreateInMemoryDbContext();
        var handler = new JoinTeamCommandHandler(dbContext);
        var result = await handler.HandleAsync(new JoinTeamCommand(new JoinTeamRequest("UNKNOWN")));

        Assert.IsType<Missing>(result.Value);
    }

    [Fact]
    public async Task UpdateTeamCommandHandler_Success_UpdatesNameAndDescription()
    {
        using var dbContext = CreateInMemoryDbContext();
        var team = new Team { Name = "Old Name", Description = "Old Desc", Slug = "old-name", JoinCode = "OLD001", IsActive = true };
        dbContext.Teams.Add(team);
        await dbContext.SaveChangesAsync();

        var handler = new UpdateTeamCommandHandler(dbContext);
        var result = await handler.HandleAsync(new UpdateTeamCommand(team.Id, new CreateTeamRequest("New Name", "New Desc")));

        Assert.NotNull(result);
        Assert.Equal("New Name", result.Name);
        Assert.Equal("New Desc", result.Description);
    }

    [Fact]
    public async Task UpdateTeamCommandHandler_NotFound_ReturnsNull()
    {
        using var dbContext = CreateInMemoryDbContext();
        var handler = new UpdateTeamCommandHandler(dbContext);
        var result = await handler.HandleAsync(new UpdateTeamCommand(Guid.NewGuid(), new CreateTeamRequest("Name", "Desc")));

        Assert.Null(result);
    }

    [Fact]
    public async Task ConfigureQualityGatesCommandHandler_Success_UpdatesCriteria()
    {
        using var dbContext = CreateInMemoryDbContext();
        var team = new Team { Name = "Gate Squad", Slug = "gate-squad", JoinCode = "GATE01", IsActive = true };
        dbContext.Teams.Add(team);
        await dbContext.SaveChangesAsync();

        var handler = new ConfigureQualityGatesCommandHandler(dbContext);
        var dor = new List<QualityGateCriterionDto> { new("dor-1", "Design ready", null, true) };
        var dod = new List<QualityGateCriterionDto> { new("dod-1", "CI green", null, true) };

        var result = await handler.HandleAsync(new ConfigureQualityGatesCommand(team.Id, new ConfigureTeamGatesRequest(dor, dod)));

        var teamDto = Assert.IsType<TeamDto>(result.Value);
        Assert.NotNull(teamDto.DorCriteria);
        Assert.Single(teamDto.DorCriteria);
        Assert.Equal("Design ready", teamDto.DorCriteria[0].Label);
    }

    [Fact]
    public async Task ConfigureQualityGatesCommandHandler_EmptyDor_ReturnsBadRequest()
    {
        using var dbContext = CreateInMemoryDbContext();
        var handler = new ConfigureQualityGatesCommandHandler(dbContext);
        var dod = new List<QualityGateCriterionDto> { new("dod-1", "CI green", null, true) };

        var result = await handler.HandleAsync(new ConfigureQualityGatesCommand(Guid.NewGuid(), new ConfigureTeamGatesRequest([], dod)));

        Assert.IsType<Invalid>(result.Value);
    }

    [Fact]
    public async Task ConfigureQualityGatesCommandHandler_EmptyDod_ReturnsBadRequest()
    {
        using var dbContext = CreateInMemoryDbContext();
        var handler = new ConfigureQualityGatesCommandHandler(dbContext);
        var dor = new List<QualityGateCriterionDto> { new("dor-1", "Design ready", null, true) };

        var result = await handler.HandleAsync(new ConfigureQualityGatesCommand(Guid.NewGuid(), new ConfigureTeamGatesRequest(dor, [])));

        Assert.IsType<Invalid>(result.Value);
    }

    [Fact]
    public async Task ConfigureQualityGatesCommandHandler_NotFound_ReturnsNotFound()
    {
        using var dbContext = CreateInMemoryDbContext();
        var handler = new ConfigureQualityGatesCommandHandler(dbContext);
        var dor = new List<QualityGateCriterionDto> { new("dor-1", "Design ready", null, true) };
        var dod = new List<QualityGateCriterionDto> { new("dod-1", "CI green", null, true) };

        var result = await handler.HandleAsync(new ConfigureQualityGatesCommand(Guid.NewGuid(), new ConfigureTeamGatesRequest(dor, dod)));

        Assert.IsType<Missing>(result.Value);
    }

    [Fact]
    public async Task GetQualityGatesQueryHandler_ReturnsDefaultCriteria_WhenNoneConfigured()
    {
        using var dbContext = CreateInMemoryDbContext();
        var team = new Team { Name = "Default Squad", Slug = "default-squad", JoinCode = "DEFT01", IsActive = true };
        dbContext.Teams.Add(team);
        await dbContext.SaveChangesAsync();

        var handler = new GetQualityGatesQueryHandler(dbContext);
        var result = await handler.HandleAsync(new GetQualityGatesQuery(team.Id));

        Assert.NotNull(result);
        Assert.NotEmpty(result.DorCriteria);
        Assert.NotEmpty(result.DodCriteria);
    }
}
