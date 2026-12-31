namespace ScrumPulse.Api.Controllers;

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Api.Filters;
using ScrumPulse.Api.Security;
using ScrumPulse.Api.Startup;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.Common.Security;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Demo;

/// <param name="JoinCode">Squad join code. Acts as the shared secret granting membership.</param>
/// <param name="DisplayName">Name recorded against anything this member creates.</param>
public record JoinSquadRequest(
    [Required(ErrorMessage = "Enter the squad join code.")]
    string? JoinCode,
    [Required(ErrorMessage = "Enter your name so your updates are attributed to you.")]
    [StringLength(60, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 60 characters.")]
    string? DisplayName);

public record VerifyPinRequest(
    [Required(ErrorMessage = "Enter the Scrum Master PIN.")]
    string? Pin);

public record MemberSignInRequest(
    [Required(ErrorMessage = "Enter your personal sign-in code.")]
    [StringLength(40, ErrorMessage = "That is too long to be a sign-in code.")]
    string? Code);

/// <param name="MemberName">Set only when it is known which member the caller is.</param>
/// <param name="IsCompanyAccount">The company said who it is and which role they have, so no PIN is needed.</param>
/// <param name="CompanySignInName">Null when company accounts are not set up.</param>
public record SessionStateResponse(
    bool IsAuthenticated,
    Guid? TeamId,
    string? TeamName,
    string Role,
    string? DisplayName,
    string? MemberName = null,
    bool IsCompanyAccount = false,
    string? CompanySignInName = null)
{
    public bool Success => IsAuthenticated;
}

/// <summary>
/// Sign-in. The join code gives access to a squad, the PIN raises that to Scrum Master, and a personal code
/// tells which member it is. An account of the company does all three.
/// </summary>
[EnableRateLimiting("auth")]
public sealed class AuthController(
    IAppDbContext dbContext,
    ISessionTokenIssuer tokenIssuer,
    ScrumMasterPin scrumMasterPin,
    CompanySignIn companySignIn,
    DemoContext demoContext,
    ILogger<AuthController> logger) : BaseApiController
{
    /// <summary>Exchanges a join code for a session.</summary>
    [AllowAnonymous]
    [HttpPost("join")]
    [ProducesResponseType(typeof(SessionStateResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SessionStateResponse>> Join(
        [FromBody] JoinSquadRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedJoinCode = request.JoinCode!.Trim();

        // Teams have no tenant filter, so this finds squads the caller does not belong to yet.
        var team = await dbContext.Teams
            .AsNoTracking()
            .FirstOrDefaultAsync(
                candidate => candidate.JoinCode == normalizedJoinCode && candidate.IsActive,
                cancellationToken);

        if (team is null)
        {
            // Without the code that was tried.
            logger.LogWarning(
                "Squad join rejected: no active squad matches the supplied code. Client {ClientIp}",
                HttpContext.Connection.RemoteIpAddress);

            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Squad not found",
                Detail = "That join code does not match an active squad."
            });
        }

        var session = new TeamSession(team.Id, RoleType.Developer, request.DisplayName!.Trim());
        IssueSessionCookie(session);

        logger.LogInformation("Squad session issued for team {TeamId} with role {Role}", team.Id, session.Role);

        return Ok(new SessionStateResponse(true, team.Id, team.Name, session.Role.ToString(), session.DisplayName));
    }

    /// <summary>Sends the browser to the sign-in page of the company.</summary>
    /// <param name="team">The squad that was open last, for people in several squads.</param>
    [AllowAnonymous]
    [HttpGet("sso")]
    [EnableRateLimiting("global")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SignInWithCompanyAccount([FromQuery] Guid? team = null, CancellationToken cancellationToken = default)
    {
        if (!companySignIn.IsEnabled || demoContext.IsActive) return NotFound();

        try
        {
            await HttpContext.ChallengeAsync(
                CompanySignIn.Scheme,
                new AuthenticationProperties { Items = { [CompanySignInSetup.PreferredTeam] = team?.ToString() } })
                .WaitAsync(cancellationToken);
            return new EmptyResult();
        }
        catch (Exception failure) when (failure is InvalidOperationException or HttpRequestException or IOException)
        {
            logger.LogError(failure, "The sign-in server of the company cannot be reached");
            return Redirect(CompanySignInResult.Failed);
        }
    }

    /// <summary>Needs a session: the PIN is not a second way into a squad.</summary>
    [HttpPost("verify-pin")]
    [ProducesResponseType(typeof(SessionStateResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<SessionStateResponse>> VerifyPin([FromBody] VerifyPinRequest request, CancellationToken cancellationToken = default)
    {
        var currentSession = User.GetTeamSession();

        if (currentSession is null)
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "No active squad session",
                Detail = "Join a squad before switching to the Scrum Master role."
            });
        }

        var teamId = currentSession.Value.TeamId;

        if (!demoContext.IsActive && !scrumMasterPin.IsConfigured)
        {
            logger.LogError("Scrum Master PIN is not configured. Set the SM_PIN environment variable.");

            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Scrum Master access unavailable",
                Detail = "PIN authentication is not configured on this server."
            });
        }

        var team = await dbContext.Teams.FirstOrDefaultAsync(candidate => candidate.Id == teamId && candidate.IsActive, cancellationToken);
        if (team is null) return Unauthorized();

        // The rate limiter counts per address, this counts per squad. Before the comparison, so requests sent at the same
        // moment count too.
        var mayTry = false;
        await dbContext.SaveWithRetryAsync(team, squad => mayTry = squad.TryStartPinAttempt(DateTime.UtcNow), cancellationToken);

        if (!mayTry)
        {
            var minutes = Math.Ceiling((team.PinLockedUntilUtc!.Value - DateTime.UtcNow).TotalMinutes);
            logger.LogWarning("PIN attempts are locked for team {TeamId}. Client {ClientIp}", teamId, HttpContext.Connection.RemoteIpAddress);

            return StatusCode(StatusCodes.Status429TooManyRequests, new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Too many wrong PINs",
                Detail = $"Too many wrong PINs for this squad. Try again in {Math.Max(minutes, 1)} minutes."
            });
        }

        if (demoContext.IsActive ? request.Pin != DemoSandbox.Pin : !scrumMasterPin.Matches(request.Pin))
        {
            logger.LogWarning(
                "Failed PIN elevation for team {TeamId} from {ClientIp}",
                teamId,
                HttpContext.Connection.RemoteIpAddress);

            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Incorrect PIN",
                Detail = "Scrum Master access denied."
            });
        }

        await dbContext.SaveWithRetryAsync(team, squad => squad.ForgetPinAttempts(), cancellationToken);

        var elevatedSession = currentSession.Value with { Role = RoleType.ScrumMaster };
        IssueSessionCookie(elevatedSession);

        logger.LogInformation("Session elevated to Scrum Master for team {TeamId}", elevatedSession.TeamId);

        return Ok(new SessionStateResponse(
            true,
            elevatedSession.TeamId,
            null,
            elevatedSession.Role.ToString(),
            elevatedSession.DisplayName));
    }

    /// <summary>Moves a Scrum Master's session to another squad.</summary>
    [RequireScrumMaster]
    [HttpPut("squad/{teamId:guid}")]
    [EnableRateLimiting("global")]
    [ProducesResponseType(typeof(SessionStateResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SessionStateResponse>> SwitchSquad(Guid teamId, CancellationToken cancellationToken = default)
    {
        var team = await dbContext.Teams
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == teamId && candidate.IsActive, cancellationToken);
        if (team is null) return NotFound();

        // The personal sign-in belongs to a member of the old squad.
        var session = User.GetTeamSession()!.Value with { TeamId = team.Id, SignInCodeId = null, MemberId = null };
        IssueSessionCookie(session);

        return Ok(new SessionStateResponse(true, team.Id, team.Name, session.Role.ToString(), session.DisplayName));
    }

    /// <summary>Signs the current squad session in as one member, using their personal code.</summary>
    [HttpPost("member")]
    [ProducesResponseType(typeof(SessionStateResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SessionStateResponse>> SignInMember(
        [FromBody] MemberSignInRequest request,
        CancellationToken cancellationToken = default)
    {
        if (User.GetTeamSession() is not { } currentSession)
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "No active squad session",
                Detail = "Join your squad before signing in."
            });
        }

        var codeHash = SignInCode.Hash(request.Code!);
        var codeId = await dbContext.MemberSignInCodes
            .AsNoTracking()
            .Where(code => code.CodeHash == codeHash && code.TeamId == currentSession.TeamId)
            .Select(code => (Guid?)code.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var memberSession = currentSession with { SignInCodeId = codeId, MemberId = null };
        var member = await dbContext.FindSignedInMemberAsync(memberSession, cancellationToken);

        if (member is null)
        {
            logger.LogWarning(
                "Personal sign-in rejected for team {TeamId} from {ClientIp}",
                currentSession.TeamId,
                HttpContext.Connection.RemoteIpAddress);

            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Code not recognised",
                Detail = "That code does not match anyone in this squad. Ask your Scrum Master for a new one."
            });
        }

        // From now on the name of the roster is used.
        memberSession = memberSession with { DisplayName = member.Name };
        IssueSessionCookie(memberSession);

        return Ok(new SessionStateResponse(
            true, memberSession.TeamId, null, memberSession.Role.ToString(), member.Name, member.Name));
    }

    /// <summary>Ends personal sign-in and keeps the squad session, for shared computers.</summary>
    [HttpDelete("member")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult SignOutMember()
    {
        if (User.GetTeamSession() is { IsPersonal: true } session)
        {
            IssueSessionCookie(session with { SignInCodeId = null, MemberId = null });
        }

        return NoContent();
    }

    /// <summary>Anonymous, so the app can ask who is signed in without getting a 401.</summary>
    [AllowAnonymous]
    [HttpGet("session")]
    [ProducesResponseType(typeof(SessionStateResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<SessionStateResponse>> GetSession(CancellationToken cancellationToken = default)
    {
        var session = User.GetTeamSession();
        if (session is null)
        {
            return Ok(new SessionStateResponse(
                false, null, null, RoleType.Developer.ToString(), null,
                CompanySignInName: companySignIn.IsEnabled && !demoContext.IsActive ? companySignIn.Name : null));
        }

        var teamName = await dbContext.Teams
            .AsNoTracking()
            .Where(team => team.Id == session.Value.TeamId)
            .Select(team => team.Name)
            .FirstOrDefaultAsync(cancellationToken);

        return Ok(new SessionStateResponse(
            true,
            session.Value.TeamId,
            teamName,
            session.Value.Role.ToString(),
            session.Value.DisplayName,
            (await dbContext.FindSignedInMemberAsync(session.Value, cancellationToken))?.Name,
            session.Value.MemberId is not null));
    }

    /// <summary>Anonymous, so signing out also works after the session has expired.</summary>
    [AllowAnonymous]
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Logout()
    {
        if (demoContext.IsActive) return NoContent();

        Response.Cookies.Delete(
            SessionCookie.ResolveName(Request.IsHttps),
            SessionCookie.BuildOptions(Request.IsHttps, expiresAt: null));

        return NoContent();
    }

    private void IssueSessionCookie(TeamSession session)
    {
        // The cookie belongs to the real squad of the visitor.
        if (demoContext.Sandbox is { } sandbox)
        {
            sandbox.Session = session;
            return;
        }

        SessionCookie.Issue(HttpContext, tokenIssuer, session);
    }
}
