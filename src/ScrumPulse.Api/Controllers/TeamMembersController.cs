namespace ScrumPulse.Api.Controllers;

using Microsoft.AspNetCore.Mvc;
using ScrumPulse.Api.Filters;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.Common.Security;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;

public class TeamMembersController(IAppDbContext dbContext, ITenantContext? tenantContext = null) : BaseApiController
{
    private const int MaxAvatarInitialsLength = 2;

    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<TeamMember>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<TeamMember>>> GetAll(
        [FromQuery] Guid? teamId = null,
        [FromQuery] bool? all = null,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.TeamMembers
            .Where(teamMember => teamMember.IsActive && !teamMember.IsDeleted);

        if (all != true)
        {
            var targetTeamId = teamId ?? tenantContext?.CurrentTeamId;
            if (targetTeamId.HasValue && targetTeamId.Value != Guid.Empty)
            {
                query = query.Where(teamMember => teamMember.TeamId == targetTeamId.Value);
            }
        }

        var members = await query
            .OrderBy(teamMember => teamMember.Name)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        // People without a squad belong to nobody, so only a Scrum Master, who can place them, sees them.
        if (all == true && IsScrumMaster())
        {
            members.AddRange(await UnassignedMembers().OrderBy(teamMember => teamMember.Name).AsNoTracking().ToListAsync(cancellationToken));
        }

        return Ok(members);
    }

    [HttpPost]
    [ProducesResponseType(typeof(TeamMember), StatusCodes.Status200OK)]
    public async Task<ActionResult<TeamMember>> Create([FromBody] CreateTeamMemberRequest request, CancellationToken cancellationToken = default)
    {
        var avatar = request.Avatar;
        if (string.IsNullOrWhiteSpace(avatar))
        {
            var initials = string.Join("", request.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(word => word[0])).ToUpper();
            avatar = initials.Length > MaxAvatarInitialsLength ? initials[..MaxAvatarInitialsLength] : initials;
        }

        var assignedTeamId = request.TeamId ?? tenantContext?.CurrentTeamId;

        var member = new TeamMember
        {
            Name = request.Name,
            Email = request.Email,
            Role = request.Role,
            Location = request.Location,
            TimeZone = request.TimeZone,
            Avatar = avatar,
            ActiveWipLimit = request.ActiveWipLimit,
            TeamId = assignedTeamId,
            IsActive = true,
            IsDeleted = false
        };

        dbContext.TeamMembers.Add(member);
        await dbContext.SaveChangesAsync(cancellationToken);
        return Ok(member);
    }

    [RequireScrumMaster]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(TeamMember), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TeamMember>> Update(Guid id, [FromBody] UpdateTeamMemberRequest request, CancellationToken cancellationToken = default)
    {
        var member = await dbContext.TeamMembers.FirstOrDefaultAsync(existingMember => existingMember.Id == id, cancellationToken);
        if (member == null) return NotFound();

        member.Name = request.Name;
        member.Email = request.Email;
        member.Role = request.Role;
        member.Location = request.Location;
        member.TimeZone = request.TimeZone;
        member.ActiveWipLimit = request.ActiveWipLimit;
        if (!string.IsNullOrWhiteSpace(request.Avatar)) member.Avatar = request.Avatar;
        if (request.TeamId.HasValue) member.TeamId = request.TeamId.Value;

        await dbContext.SaveChangesAsync(cancellationToken);
        return Ok(member);
    }

    [RequireScrumMaster]
    [HttpPut("{id:guid}/squad")]
    [ProducesResponseType(typeof(TeamMember), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TeamMember>> AssignSquad(Guid id, [FromBody] AssignMemberSquadRequest request, CancellationToken cancellationToken = default)
    {
        var member = await dbContext.TeamMembers.FirstOrDefaultAsync(existingMember => existingMember.Id == id, cancellationToken)
            ?? await UnassignedMembers().FirstOrDefaultAsync(existingMember => existingMember.Id == id, cancellationToken);
        if (member == null) return NotFound();

        member.TeamId = request.TeamId;
        await dbContext.SaveChangesAsync(cancellationToken);
        return Ok(member);
    }

    /// <summary>The squad filter hides everyone outside the caller's squad, including people without one.</summary>
    private IQueryable<TeamMember> UnassignedMembers() =>
        dbContext.TeamMembers.IgnoreQueryFilters().Where(teamMember => teamMember.TeamId == null && teamMember.IsActive && !teamMember.IsDeleted);

    private bool IsScrumMaster() => HttpContext?.User.GetTeamSession() is { IsPrivileged: true };

    /// <summary>Issues a member's personal sign-in code, replacing any earlier one.</summary>
    [RequireScrumMaster]
    [HttpPost("{id:guid}/sign-in-code")]
    [ProducesResponseType(typeof(MemberSignInCodeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MemberSignInCodeResponse>> IssueSignInCode(Guid id, CancellationToken cancellationToken = default)
    {
        var member = await dbContext.TeamMembers.AsNoTracking().FirstOrDefaultAsync(existingMember => existingMember.Id == id, cancellationToken);
        if (member == null) return NotFound();

        var previousCodes = await dbContext.MemberSignInCodes.Where(existing => existing.TeamMemberId == id).ToListAsync(cancellationToken);
        dbContext.MemberSignInCodes.RemoveRange(previousCodes);

        var code = SignInCode.Generate();
        dbContext.MemberSignInCodes.Add(new MemberSignInCode
        {
            TeamMemberId = id,
            TeamId = member.TeamId,
            CodeHash = SignInCode.Hash(code)
        });

        await dbContext.SaveChangesAsync(cancellationToken);
        return Ok(new MemberSignInCodeResponse(code));
    }

    [RequireScrumMaster]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken = default)
    {
        var member = await dbContext.TeamMembers.FirstOrDefaultAsync(existingMember => existingMember.Id == id, cancellationToken);
        if (member == null) return NotFound();

        member.IsActive = false;
        member.IsDeleted = true;
        await dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
