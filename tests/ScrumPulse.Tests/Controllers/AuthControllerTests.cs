namespace ScrumPulse.Tests.Controllers;

using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.Api.Controllers;
using ScrumPulse.Api.Security;
using ScrumPulse.Application.Common.Security;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Demo;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Security;
using Xunit;

public class AuthControllerTests
{
    private const string CorrectPin = "4821";
    private const string JoinCode = "SQUAD-42";

    /// <summary>
    /// Builds a controller over an in-memory database seeded with one joinable squad.
    /// </summary>
    private static (AuthController Controller, AppDbContext DbContext, Guid TeamId) CreateController(
        string? configuredPin = CorrectPin,
        ClaimsPrincipal? caller = null)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"auth-tests-{Guid.NewGuid()}")
            .Options;

        var dbContext = new AppDbContext(options);

        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = "Platform Squad",
            Slug = "platform-squad",
            JoinCode = JoinCode,
            IsActive = true
        };

        dbContext.Teams.Add(team);
        dbContext.SaveChanges();

        var settings = new Dictionary<string, string?>
        {
            ["Auth:ScrumMasterPin"] = configuredPin,
            ["Auth:SessionSigningKey"] = "test-signing-key-that-is-long-enough-to-be-valid"
        };

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var signingKey = SessionSigningKey.Resolve(configuration, isDevelopment: true);

        var controller = new AuthController(
            dbContext,
            new JwtSessionTokenIssuer(signingKey),
            TestMediator.Pin(configuredPin),
            new CompanySignIn("", "", "", "", null),
            new DemoContext(),
            NullLogger<AuthController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = caller ?? new ClaimsPrincipal(new ClaimsIdentity()) }
            }
        };

        return (controller, dbContext, team.Id);
    }

    private static ClaimsPrincipal CreateSession(Guid teamId, RoleType role) =>
        new(new ClaimsIdentity(
            [
                new Claim(ScrumPulseClaimTypes.TeamId, teamId.ToString()),
                new Claim(ScrumPulseClaimTypes.TeamRole, role.ToString()),
                new Claim(ScrumPulseClaimTypes.DisplayName, "Ranjitha")
            ],
            authenticationType: "TestSession"));

    private static bool HasSessionCookie(ControllerBase controller) =>
        controller.Response.Headers.SetCookie
            .Any(header => header is not null && header.Contains("ScrumPulseSession", StringComparison.Ordinal));

    [Fact]
    public async Task Join_WithCorrectJoinCode_IssuesDeveloperSession()
    {
        var (controller, _, teamId) = CreateController();

        var result = await controller.Join(new JoinSquadRequest(JoinCode, "Ranjitha"));

        var response = Assert.IsType<SessionStateResponse>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.True(response.IsAuthenticated);
        Assert.Equal(teamId, response.TeamId);
        Assert.Equal(nameof(RoleType.Developer), response.Role);
        Assert.True(HasSessionCookie(controller), "Joining a squad must issue a session cookie.");
    }

    [Fact]
    public async Task Join_WithUnknownJoinCode_IsRejectedAndIssuesNoSession()
    {
        var (controller, _, _) = CreateController();

        var result = await controller.Join(new JoinSquadRequest("NOT-A-REAL-CODE", "Mallory"));

        Assert.IsType<UnauthorizedObjectResult>(result.Result);
        Assert.False(HasSessionCookie(controller), "A failed join must not issue a session.");
    }

    [Fact]
    public async Task Join_WithInactiveSquad_IsRejected()
    {
        var (controller, dbContext, teamId) = CreateController();

        var team = await dbContext.Teams.FirstAsync(candidate => candidate.Id == teamId);
        team.IsActive = false;
        await dbContext.SaveChangesAsync();

        var result = await controller.Join(new JoinSquadRequest(JoinCode, "Ranjitha"));

        Assert.IsType<UnauthorizedObjectResult>(result.Result);
    }

    [Fact]
    public async Task VerifyPin_WithCorrectPin_ElevatesExistingSession()
    {
        var (controller, _, teamId) = CreateController();
        controller.ControllerContext.HttpContext.User = CreateSession(teamId, RoleType.Developer);

        var result = await controller.VerifyPin(new VerifyPinRequest(CorrectPin));

        var response = Assert.IsType<SessionStateResponse>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(nameof(RoleType.ScrumMaster), response.Role);

        // Elevation must stay inside the squad the caller already belongs to.
        Assert.Equal(teamId, response.TeamId);
        Assert.True(HasSessionCookie(controller), "Elevation must re-issue the session cookie.");
    }

    [Fact]
    public async Task VerifyPin_WithoutAnExistingSession_IsRejected()
    {
        var (controller, _, _) = CreateController();

        var result = await controller.VerifyPin(new VerifyPinRequest(CorrectPin));

        Assert.IsType<UnauthorizedObjectResult>(result.Result);
        Assert.False(HasSessionCookie(controller));
    }

    [Fact]
    public async Task VerifyPin_WithIncorrectPin_DoesNotElevate()
    {
        var (controller, _, teamId) = CreateController();
        controller.ControllerContext.HttpContext.User = CreateSession(teamId, RoleType.Developer);

        var result = await controller.VerifyPin(new VerifyPinRequest("0000"));

        Assert.IsType<UnauthorizedObjectResult>(result.Result);
        Assert.False(HasSessionCookie(controller));
    }

    [Fact]
    public async Task VerifyPin_ForASquadThatIsGone_IsRejected()
    {
        var (controller, _, _) = CreateController(caller: CreateSession(Guid.NewGuid(), RoleType.Developer));

        Assert.IsType<UnauthorizedResult>((await controller.VerifyPin(new VerifyPinRequest(CorrectPin))).Result);
        Assert.False(HasSessionCookie(controller));
    }

    [Fact]
    public async Task VerifyPin_AfterTenWrongAttempts_RefusesEvenTheRightPinUntilTheLockEnds()
    {
        var (controller, dbContext, teamId) = CreateController();
        controller.ControllerContext.HttpContext.User = CreateSession(teamId, RoleType.Developer);
        for (var attempt = 0; attempt < 10; attempt++) await controller.VerifyPin(new VerifyPinRequest("0000"));

        var refused = Assert.IsType<ObjectResult>((await controller.VerifyPin(new VerifyPinRequest(CorrectPin))).Result);
        Assert.Equal(StatusCodes.Status429TooManyRequests, refused.StatusCode);
        Assert.Contains("15 minutes", Assert.IsType<ProblemDetails>(refused.Value).Detail);
        Assert.False(HasSessionCookie(controller));

        var team = await dbContext.Teams.SingleAsync();
        team.PinLockedUntilUtc = DateTime.UtcNow.AddSeconds(-1);
        await dbContext.SaveChangesAsync();
        Assert.IsType<OkObjectResult>((await controller.VerifyPin(new VerifyPinRequest(CorrectPin))).Result);
        Assert.Equal((0, null), (team.FailedPinAttempts, team.PinLockedUntilUtc));
    }

    [Fact]
    public void PinLock_LastsAnHourFromTheSecondTime()
    {
        var team = new Team();
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        for (var attempt = 0; attempt < 10; attempt++) Assert.True(team.TryStartPinAttempt(now));
        Assert.False(team.TryStartPinAttempt(now.AddMinutes(14)));

        Assert.True(team.TryStartPinAttempt(now.AddMinutes(16)));

        Assert.Equal(now.AddMinutes(76), team.PinLockedUntilUtc);
    }

    [Fact]
    public async Task PersonalSignIn_NeedsASquadSessionFirst()
    {
        var (controller, _, _) = CreateController();

        Assert.IsType<UnauthorizedObjectResult>((await controller.SignInMember(new MemberSignInRequest("ABCD-1234"))).Result);
        Assert.IsType<NoContentResult>(controller.SignOutMember());
        Assert.False(HasSessionCookie(controller));
    }

    [Fact]
    public async Task VerifyPin_WhenPinNotConfigured_RefusesRatherThanAllowing()
    {
        // A deployment that forgot to set SM_PIN must deny elevation, not grant it.
        var (controller, _, _) = CreateController(
            configuredPin: null,
            caller: CreateSession(Guid.NewGuid(), RoleType.Developer));

        var result = await controller.VerifyPin(new VerifyPinRequest("anything"));

        Assert.IsType<UnauthorizedObjectResult>(result.Result);
    }

    [Fact]
    public async Task GetSession_ForAnonymousCaller_ReportsUnauthenticated()
    {
        var (controller, _, _) = CreateController();

        var result = await controller.GetSession();

        var response = Assert.IsType<SessionStateResponse>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.False(response.IsAuthenticated);
        Assert.Null(response.TeamId);
    }

    [Fact]
    public async Task GetSession_ForActiveSession_ReportsTeamAndRole()
    {
        var (controller, _, teamId) = CreateController();
        controller.ControllerContext.HttpContext.User = CreateSession(teamId, RoleType.ScrumMaster);

        var result = await controller.GetSession();

        var response = Assert.IsType<SessionStateResponse>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.True(response.IsAuthenticated);
        Assert.Equal(teamId, response.TeamId);
        Assert.Equal("Platform Squad", response.TeamName);
        Assert.Equal(nameof(RoleType.ScrumMaster), response.Role);
    }

    [Fact]
    public async Task Join_IssuesCookieThatScriptCannotReadAndOtherSitesCannotSend()
    {
        var (controller, _, _) = CreateController();

        await controller.Join(new JoinSquadRequest(JoinCode, "Ranjitha"));

        var cookie = Assert.Single(controller.Response.Headers.SetCookie.ToArray());
        Assert.NotNull(cookie);

        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
    }
}
