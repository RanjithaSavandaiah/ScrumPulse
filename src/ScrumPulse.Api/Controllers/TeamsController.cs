namespace ScrumPulse.Api.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;
using ScrumPulse.Api.Filters;
using ScrumPulse.Application.CQRS;
using ScrumPulse.Application.CQRS.Teams;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.Common.Security;
using ScrumPulse.Application.DTOs;

public class TeamsController(IMediator mediator, IIdempotencyStore idempotencyStore) : BaseApiController
{
    /// <summary>Anonymous, because the app asks before anyone has signed in. Strangers get an empty list.</summary>
    [AllowAnonymous]
    [HttpGet]
    [OutputCache(NoStore = true)]
    [ProducesResponseType(typeof(IEnumerable<TeamDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<TeamDto>>> GetAll(CancellationToken cancellationToken = default) =>
        User.GetTeamSession() is null
            ? Ok(Array.Empty<TeamDto>())
            : Ok((await mediator.QueryAsync(new GetTeamsQuery(), cancellationToken)).Select(HideJoinCodeFromOutsiders));

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(TeamDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TeamDto>> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        var team = await mediator.QueryAsync(new GetTeamByIdQuery(id), cancellationToken);
        return team != null ? Ok(HideJoinCodeFromOutsiders(team)) : NotFound();
    }

    [HttpPost]
    [RequireScrumMaster]
    [ProducesResponseType(typeof(TeamDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TeamDto>> Create(
        [FromBody] CreateTeamRequest request,
        [FromHeader(Name = "X-Idempotency-Key")] string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        idempotencyKey = User.OwnRequestKey("Team", idempotencyKey);
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var cached = await idempotencyStore.GetResponseAsync<TeamDto>(idempotencyKey, cancellationToken);
            if (cached != null) return Ok(cached);
        }

        var result = await mediator.SendAsync(new CreateTeamCommand(request), cancellationToken);
        if (result is not TeamDto team)
        {
            return Answer(result);
        }

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            await idempotencyStore.SaveResponseAsync(idempotencyKey, team, null, cancellationToken);
        }

        return CreatedAtAction(nameof(GetById), new { id = team.Id }, team);
    }

    [HttpPost("join")]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(TeamDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TeamDto>> Join([FromBody] JoinTeamRequest request, CancellationToken cancellationToken = default)
    {
        return Answer(await mediator.SendAsync(new JoinTeamCommand(request), cancellationToken));
    }

    [HttpPut("{id:guid}")]
    [RequireScrumMaster]
    [ProducesResponseType(typeof(TeamDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TeamDto>> Update(Guid id, [FromBody] CreateTeamRequest request, CancellationToken cancellationToken = default)
    {
        var team = await mediator.SendAsync(new UpdateTeamCommand(id, request), cancellationToken);
        return team != null ? Ok(HideJoinCodeFromOutsiders(team)) : NotFound();
    }

    /// <summary>Replaces the squad's join code. People already in the squad stay signed in.</summary>
    [HttpPost("{id:guid}/join-code")]
    [RequireScrumMaster]
    [ProducesResponseType(typeof(TeamDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TeamDto>> ChangeJoinCode(Guid id, CancellationToken cancellationToken = default)
    {
        var team = await mediator.SendAsync(new ChangeJoinCodeCommand(id), cancellationToken);
        return team != null ? Ok(team) : NotFound();
    }

    [HttpPut("{id:guid}/quality-gates")]
    [RequireScrumMaster]
    [ProducesResponseType(typeof(TeamDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TeamDto>> ConfigureQualityGates(
        Guid id,
        [FromBody] ConfigureTeamGatesRequest request,
        CancellationToken cancellationToken = default)
    {
        return Answer(await mediator.SendAsync(new ConfigureQualityGatesCommand(id, request), cancellationToken));
    }

    [HttpGet("{id:guid}/quality-gates")]
    [ProducesResponseType(typeof(ConfigureTeamGatesRequest), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConfigureTeamGatesRequest>> GetQualityGates(Guid id, CancellationToken cancellationToken = default)
    {
        var gates = await mediator.QueryAsync(new GetQualityGatesQuery(id), cancellationToken);
        return gates != null ? Ok(gates) : NotFound();
    }

    /// <summary>Only members and privileged roles may see the join code.</summary>
    private TeamDto HideJoinCodeFromOutsiders(TeamDto team)
    {
        var mayShareCode = User.GetTeamSession() is { } session && (session.IsPrivileged || session.TeamId == team.Id);
        return mayShareCode ? team : team with { JoinCode = string.Empty };
    }
}
