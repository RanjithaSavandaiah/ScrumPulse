namespace ScrumPulse.Application.CQRS.Teams;

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Mapping;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Entities;

public record GetTeamsQuery : IQuery<IEnumerable<TeamDto>>;

public class GetTeamsQueryHandler(IAppDbContext dbContext) : IQueryHandler<GetTeamsQuery, IEnumerable<TeamDto>>
{
    public async Task<IEnumerable<TeamDto>> HandleAsync(GetTeamsQuery query, CancellationToken cancellationToken = default)
    {
        var teams = await dbContext.Teams
            .Where(team => team.IsActive)
            .OrderBy(team => team.Name)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return teams.ToDtos();
    }
}

public record GetTeamByIdQuery(Guid Id) : IQuery<TeamDto?>;

public class GetTeamByIdQueryHandler(IAppDbContext dbContext) : IQueryHandler<GetTeamByIdQuery, TeamDto?>
{
    public async Task<TeamDto?> HandleAsync(GetTeamByIdQuery query, CancellationToken cancellationToken = default)
    {
        var team = await dbContext.Teams.FirstOrDefaultAsync(teamEntity => teamEntity.Id == query.Id, cancellationToken);
        return team?.ToDto();
    }
}

public record GetQualityGatesQuery(Guid TeamId) : IQuery<ConfigureTeamGatesRequest?>;

public class GetQualityGatesQueryHandler(IAppDbContext dbContext) : IQueryHandler<GetQualityGatesQuery, ConfigureTeamGatesRequest?>
{
    public async Task<ConfigureTeamGatesRequest?> HandleAsync(GetQualityGatesQuery query, CancellationToken cancellationToken = default)
    {
        var team = await dbContext.Teams.FirstOrDefaultAsync(teamEntity => teamEntity.Id == query.TeamId, cancellationToken);
        if (team == null) return null;

        return new ConfigureTeamGatesRequest(team.DorCriteria, team.DodCriteria);
    }
}

public record CreateTeamCommand(CreateTeamRequest Request) : ICommand<Result<TeamDto>>;

public class CreateTeamCommandHandler(IAppDbContext dbContext) : ICommandHandler<CreateTeamCommand, Result<TeamDto>>
{
    private const int MinSlugRandomSuffix = 100;
    private const int MaxSlugRandomSuffix = 1000;
    private const int MinFallbackSlugRandom = 1000;
    private const int MaxFallbackSlugRandom = 10000;

    public async Task<Result<TeamDto>> HandleAsync(CreateTeamCommand command, CancellationToken cancellationToken = default)
    {
        var request = command.Request;
        var trimmedName = request.Name.Trim();
        var existingActiveTeam = await dbContext.Teams
            .FirstOrDefaultAsync(team => team.IsActive && team.Name.ToLower() == trimmedName.ToLower(), cancellationToken);
        if (existingActiveTeam != null)
        {
            return new AlreadyExists($"A squad named '{trimmedName}' already exists.");
        }

        var slug = GenerateSlug(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug);
        var existingSlug = await dbContext.Teams.AnyAsync(team => team.Slug == slug, cancellationToken);
        if (existingSlug)
        {
            slug = $"{slug}-{RandomNumberGenerator.GetInt32(MinSlugRandomSuffix, MaxSlugRandomSuffix)}";
        }

        var joinCode = await SquadJoinCode.GenerateUnusedAsync(dbContext, cancellationToken);

        var team = new Team
        {
            Name = trimmedName,
            Slug = slug,
            Description = request.Description?.Trim() ?? string.Empty,
            JoinCode = joinCode,
            IsActive = true
        };

        dbContext.Teams.Add(team);
        await dbContext.SaveChangesAsync(cancellationToken);

        return team.ToDto();
    }

    private static string GenerateSlug(string input)
    {
        var slug = input.ToLowerInvariant().Trim();
        slug = Regex.Replace(slug, @"[^a-z0-9\s-]", "");
        slug = Regex.Replace(slug, @"\s+", "-").Trim('-');
        return string.IsNullOrWhiteSpace(slug) ? $"team-{RandomNumberGenerator.GetInt32(MinFallbackSlugRandom, MaxFallbackSlugRandom)}" : slug;
    }
}

public static class SquadJoinCode
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int Length = 8;

    public static async Task<string> GenerateUnusedAsync(IAppDbContext dbContext, CancellationToken cancellationToken)
    {
        string code;

        do
        {
            code = RandomNumberGenerator.GetString(Alphabet, Length);
        }
        while (await dbContext.Teams.AnyAsync(team => team.JoinCode == code, cancellationToken));

        return code;
    }
}

/// <summary>Replaces a squad's join code, so the old one no longer lets anyone in.</summary>
public record ChangeJoinCodeCommand(Guid Id) : ICommand<TeamDto?>;

public class ChangeJoinCodeCommandHandler(IAppDbContext dbContext) : ICommandHandler<ChangeJoinCodeCommand, TeamDto?>
{
    public async Task<TeamDto?> HandleAsync(ChangeJoinCodeCommand command, CancellationToken cancellationToken = default)
    {
        var team = await dbContext.Teams.FirstOrDefaultAsync(teamEntity => teamEntity.Id == command.Id && teamEntity.IsActive, cancellationToken);
        if (team == null) return null;

        team.JoinCode = await SquadJoinCode.GenerateUnusedAsync(dbContext, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return team.ToDto();
    }
}

public record JoinTeamCommand(JoinTeamRequest Request) : ICommand<Result<TeamDto>>;

public class JoinTeamCommandHandler(IAppDbContext dbContext) : ICommandHandler<JoinTeamCommand, Result<TeamDto>>
{
    public async Task<Result<TeamDto>> HandleAsync(JoinTeamCommand command, CancellationToken cancellationToken = default)
    {
        var code = command.Request.JoinCode.Trim().ToUpperInvariant();
        var team = await dbContext.Teams.FirstOrDefaultAsync(teamEntity => teamEntity.JoinCode == code && teamEntity.IsActive, cancellationToken);
        if (team == null)
        {
            return new Missing("No active team found with the specified join code.");
        }

        return team.ToDto();
    }
}

public record UpdateTeamCommand(Guid Id, CreateTeamRequest Request) : ICommand<TeamDto?>;

public class UpdateTeamCommandHandler(IAppDbContext dbContext) : ICommandHandler<UpdateTeamCommand, TeamDto?>
{
    public async Task<TeamDto?> HandleAsync(UpdateTeamCommand command, CancellationToken cancellationToken = default)
    {
        var team = await dbContext.Teams.FirstOrDefaultAsync(teamEntity => teamEntity.Id == command.Id, cancellationToken);
        if (team == null) return null;

        team.Name = command.Request.Name.Trim();
        if (!string.IsNullOrWhiteSpace(command.Request.Description))
            team.Description = command.Request.Description.Trim();

        await dbContext.SaveChangesAsync(cancellationToken);
        return team.ToDto();
    }
}

public record ConfigureQualityGatesCommand(Guid Id, ConfigureTeamGatesRequest Request) : ICommand<Result<TeamDto>>;

public class ConfigureQualityGatesCommandHandler(IAppDbContext dbContext) : ICommandHandler<ConfigureQualityGatesCommand, Result<TeamDto>>
{
    public async Task<Result<TeamDto>> HandleAsync(ConfigureQualityGatesCommand command, CancellationToken cancellationToken = default)
    {
        var request = command.Request;
        if (request.DorCriteria == null || request.DorCriteria.Count == 0)
        {
            return new Invalid("At least one Definition of Ready (DoR) criterion is required.");
        }

        if (request.DodCriteria == null || request.DodCriteria.Count == 0)
        {
            return new Invalid("At least one Definition of Done (DoD) criterion is required.");
        }

        var team = await dbContext.Teams.FirstOrDefaultAsync(teamEntity => teamEntity.Id == command.Id, cancellationToken);
        if (team == null)
        {
            return new Missing("Team not found");
        }

        var sanitizedDor = request.DorCriteria.Select(criterion =>
            criterion with { Id = string.IsNullOrWhiteSpace(criterion.Id) ? $"dor-{Guid.NewGuid():N}" : criterion.Id.Trim(), Label = criterion.Label.Trim() }).ToList();
        var sanitizedDod = request.DodCriteria.Select(criterion =>
            criterion with { Id = string.IsNullOrWhiteSpace(criterion.Id) ? $"dod-{Guid.NewGuid():N}" : criterion.Id.Trim(), Label = criterion.Label.Trim() }).ToList();

        team.DorChecklistJson = JsonSerializer.Serialize(sanitizedDor);
        team.DodChecklistJson = JsonSerializer.Serialize(sanitizedDod);

        await dbContext.SaveChangesAsync(cancellationToken);
        return team.ToDto();
    }
}
