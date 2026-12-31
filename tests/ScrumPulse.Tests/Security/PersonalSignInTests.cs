namespace ScrumPulse.Tests.Security;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.Api.Controllers;
using ScrumPulse.Api.Security;
using ScrumPulse.Application.Common.Security;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure;
using ScrumPulse.Infrastructure.Demo;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Security;
using ScrumPulse.Infrastructure.Services;
using Xunit;

public class PersonalSignInTests
{
    private static readonly Guid SquadA = Guid.NewGuid();
    private static readonly Guid SquadB = Guid.NewGuid();
    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:ScrumMasterPin"] = "4821",
            ["Auth:SessionSigningKey"] = "test-signing-key-that-is-long-enough-to-be-valid"
        })
        .Build();

    private readonly string _database = $"personal-sign-in-{Guid.NewGuid()}";

    [Fact]
    public async Task SignedInMember_SeesTheirOwnRecordsAndNobodyElses()
    {
        var anna = await AddMemberAsync(SquadA, "Anna", "For Anna");
        await AddMemberAsync(SquadA, "Bo", "For Bo");

        var session = await SignInAsync(SquadA, await IssueCodeAsync(SquadA, anna));

        var record = Assert.Single(await ReadMineAsync(session));
        Assert.Equal("For Anna", record.ScrumMasterFeedback);
        Assert.Equal("Anna", session.DisplayName);
        Assert.Equal(RoleType.Developer, session.Role);
    }

    [Fact]
    public async Task SquadMembershipAlone_DoesNotOpenAnyRecord()
    {
        await AddMemberAsync(SquadA, "Anna", "For Anna");

        // Joining as "Anna" proves nothing: the display name is whatever the caller typed.
        var result = await MyFeedback(new TeamSession(SquadA, RoleType.Developer, "Anna")).GetMine();

        Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<ObjectResult>(result.Result).StatusCode);
    }

    [Fact]
    public async Task ReplacingACode_EndsSessionsThatUsedTheOldOne()
    {
        var anna = await AddMemberAsync(SquadA, "Anna", "For Anna");
        var oldCode = await IssueCodeAsync(SquadA, anna);
        var oldSession = await SignInAsync(SquadA, oldCode);

        var newCode = await IssueCodeAsync(SquadA, anna);

        Assert.NotNull((await MyFeedback(oldSession).GetMine()).Result as ObjectResult);
        Assert.Equal(StatusCodes.Status403Forbidden, ((ObjectResult)(await MyFeedback(oldSession).GetMine()).Result!).StatusCode);
        Assert.IsType<UnauthorizedObjectResult>((await TrySignInAsync(SquadA, oldCode)).Result);
        Assert.Single(await ReadMineAsync(await SignInAsync(SquadA, newCode)));
    }

    [Fact]
    public async Task RemovedMember_LosesAccess()
    {
        var anna = await AddMemberAsync(SquadA, "Anna", "For Anna");
        var session = await SignInAsync(SquadA, await IssueCodeAsync(SquadA, anna));

        await TeamMembers(SquadA).Delete(anna);

        Assert.Equal(StatusCodes.Status403Forbidden, ((ObjectResult)(await MyFeedback(session).GetMine()).Result!).StatusCode);
    }

    [Fact]
    public async Task CodeFromAnotherSquad_IsRejected()
    {
        var memberId = await AddMemberAsync(SquadB, "Bo", "For Bo");
        var code = await IssueCodeAsync(SquadB, memberId);

        Assert.IsType<UnauthorizedObjectResult>((await TrySignInAsync(SquadA, code)).Result);
        Assert.IsType<NotFoundResult>((await TeamMembers(SquadA).IssueSignInCode(memberId)).Result);
    }

    [Fact]
    public async Task SignIn_IgnoresCaseAndSpacing_AndStoresOnlyAHash()
    {
        var anna = await AddMemberAsync(SquadA, "Anna", "For Anna");
        var code = await IssueCodeAsync(SquadA, anna);

        await SignInAsync(SquadA, $" {code.ToLowerInvariant().Replace('-', ' ')} ");

        await using var dbContext = Db(SquadA);
        Assert.DoesNotContain(code, (await dbContext.MemberSignInCodes.SingleAsync()).CodeHash);
    }

    [Fact]
    public async Task EnteringTheScrumMasterPin_KeepsPersonalSignIn_AndSigningOutEndsIt()
    {
        var anna = await AddMemberAsync(SquadA, "Anna", "For Anna");
        var session = await SignInAsync(SquadA, await IssueCodeAsync(SquadA, anna));
        await using var dbContext = Db(SquadA);
        dbContext.Teams.Add(new Team { Id = SquadA, Name = "Squad A", Slug = "a", JoinCode = "SECRET1", IsActive = true });
        await dbContext.SaveChangesAsync();

        var auth = Auth(session);
        await auth.VerifyPin(new VerifyPinRequest("4821"));
        var elevated = IssuedSession(auth);
        Assert.Equal(RoleType.ScrumMaster, elevated.Role);
        Assert.Equal(session.SignInCodeId, elevated.SignInCodeId);

        auth = Auth(elevated);
        auth.SignOutMember();
        Assert.Null(IssuedSession(auth).SignInCodeId);
        Assert.Equal(SquadA, IssuedSession(auth).TeamId);
    }

    [Theory]
    [InlineData("/api/my/feedback")]
    [InlineData("/api/auth/session")]
    public async Task PersonalResponses_AreNeverCached(string path)
    {
        var http = new DefaultHttpContext { User = Principal(new TeamSession(SquadA, RoleType.Developer, "Anna", Guid.NewGuid())) };
        http.Request.Method = "GET";
        http.Request.Path = path;
        var context = new OutputCacheContext { HttpContext = http };

        await new TenantOutputCachePolicy().CacheRequestAsync(context, default);

        Assert.False(context.EnableOutputCaching);
    }

    [Theory]
    [InlineData("Outsider", false)]
    [InlineData("Member", true)]
    [InlineData("ScrumMaster", true)]
    public async Task JoinCodes_AreHiddenFromOutsiders(string caller, bool visible)
    {
        await using var dbContext = Db(SquadA);
        dbContext.Teams.Add(new Team { Id = SquadA, Name = "Squad A", Slug = "a", JoinCode = "SECRET1", IsActive = true });
        await dbContext.SaveChangesAsync();

        var session = caller switch
        {
            "Outsider" => new TeamSession(SquadB, RoleType.Developer, "X"),
            "Member" => new TeamSession(SquadA, RoleType.Developer, "X"),
            _ => new TeamSession(SquadB, RoleType.ScrumMaster, "X")
        };
        var controller = WithSession(new TeamsController(TestMediator.For(dbContext), new MemoryIdempotencyStore()), session);

        var listed = Assert.IsAssignableFrom<IEnumerable<TeamDto>>(((OkObjectResult)(await controller.GetAll()).Result!).Value);
        var single = Assert.IsType<TeamDto>(((OkObjectResult)(await controller.GetById(SquadA)).Result!).Value);

        Assert.Equal(visible ? "SECRET1" : "", Assert.Single(listed).JoinCode);
        Assert.Equal(visible ? "SECRET1" : "", single.JoinCode);
    }

    [Fact]
    public async Task ExistingDatabase_GainsTheCodeTableOnStartup()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection, options => options.MigrationsAssembly(DependencyInjection.SqliteMigrations)).Options);
        await dbContext.GetService<IMigrator>().MigrateAsync("InitialCreate");
        await dbContext.Database.ExecuteSqlRawAsync("DROP TABLE \"MemberSignInCodes\"; DROP TABLE \"__EFMigrationsHistory\";");

        await new DatabaseMigrator(dbContext, NullLogger.Instance).MigrateAsync();

        var member = new TeamMember { Name = "Anna" };
        dbContext.TeamMembers.Add(member);
        dbContext.MemberSignInCodes.Add(new MemberSignInCode { TeamMemberId = member.Id, TeamId = SquadA, CodeHash = "hash" });
        await dbContext.SaveChangesAsync();
        Assert.Equal("hash", (await dbContext.MemberSignInCodes.AsNoTracking().SingleAsync()).CodeHash);
    }

    private AppDbContext Db(Guid teamId) =>
        new(
            new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(_database).Options,
            new TenantContext { CurrentTeamId = teamId, CurrentUser = "Test" });

    private async Task<Guid> AddMemberAsync(Guid teamId, string name, string feedback)
    {
        await using var dbContext = Db(teamId);
        var member = new TeamMember { Id = Guid.NewGuid(), Name = name };
        dbContext.TeamMembers.Add(member);
        dbContext.Monthly1on1Feedbacks.Add(new Monthly1on1Feedback { TeamMemberId = member.Id, ScrumMasterFeedback = feedback });
        await dbContext.SaveChangesAsync();
        return member.Id;
    }

    private async Task<string> IssueCodeAsync(Guid teamId, Guid memberId)
    {
        var result = await TeamMembers(teamId).IssueSignInCode(memberId);
        return Assert.IsType<MemberSignInCodeResponse>(Assert.IsType<OkObjectResult>(result.Result).Value).Code;
    }

    private Task<ActionResult<SessionStateResponse>> TrySignInAsync(Guid teamId, string code) =>
        Auth(new TeamSession(teamId, RoleType.Developer, "Typed name")).SignInMember(new MemberSignInRequest(code));

    private async Task<TeamSession> SignInAsync(Guid teamId, string code)
    {
        var auth = Auth(new TeamSession(teamId, RoleType.Developer, "Typed name"));
        Assert.IsType<OkObjectResult>((await auth.SignInMember(new MemberSignInRequest(code))).Result);
        return IssuedSession(auth);
    }

    private async Task<List<MonthlyFeedbackDto>> ReadMineAsync(TeamSession session)
    {
        var result = Assert.IsType<OkObjectResult>((await MyFeedback(session).GetMine()).Result);
        return [.. Assert.IsAssignableFrom<IEnumerable<MonthlyFeedbackDto>>(result.Value)];
    }

    private TeamMembersController TeamMembers(Guid teamId) =>
        new(Db(teamId), new TenantContext { CurrentTeamId = teamId });

    private MyFeedbackController MyFeedback(TeamSession session) =>
        WithSession(new MyFeedbackController(Db(session.TeamId)), session);

    private AuthController Auth(TeamSession session) =>
        WithSession(
            new AuthController(
                Db(session.TeamId),
                new JwtSessionTokenIssuer(SessionSigningKey.Resolve(Configuration, isDevelopment: true)),
                TestMediator.Pin("4821"),
                new CompanySignIn("", "", "", "", null),
                new DemoContext(),
                NullLogger<AuthController>.Instance),
            session);

    private static T WithSession<T>(T controller, TeamSession? session)
        where T : ControllerBase
    {
        var user = session is { } active ? Principal(active) : new ClaimsPrincipal(new ClaimsIdentity());
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } };
        return controller;
    }

    private static ClaimsPrincipal Principal(TeamSession session)
    {
        var token = new JwtSessionTokenIssuer(SessionSigningKey.Resolve(Configuration, isDevelopment: true))
            .IssueToken(session, TimeSpan.FromHours(1));
        return new ClaimsPrincipal(new ClaimsIdentity(new JwtSecurityTokenHandler().ReadJwtToken(token).Claims, "Test"));
    }

    /// <summary>Reads the session back out of the cookie the controller set, as the browser would return it.</summary>
    private static TeamSession IssuedSession(ControllerBase controller)
    {
        var cookie = Assert.Single(controller.Response.Headers.SetCookie.ToArray())!;
        var token = cookie[(cookie.IndexOf('=') + 1)..cookie.IndexOf(';')];
        var claims = new JwtSecurityTokenHandler().ReadJwtToken(token).Claims;
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")).GetTeamSession()!.Value;
    }
}
