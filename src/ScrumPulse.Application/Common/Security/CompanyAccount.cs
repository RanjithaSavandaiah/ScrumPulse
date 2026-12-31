namespace ScrumPulse.Application.Common.Security;

using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Domain.Enums;

/// <summary>Who the sign-in server of the company says somebody is.</summary>
public sealed record CompanyAccount(IReadOnlyList<string> Emails, bool IsScrumMaster)
{
    /// <summary>
    /// The role that IT gives to a person in the sign-in server. The role on the roster is not used, because every
    /// member can add people there.
    /// </summary>
    public const string ScrumMasterRole = "ScrumMaster";

    public static CompanyAccount From(ClaimsPrincipal principal)
    {
        string? Claim(string type) => principal.FindFirst(type)?.Value;

        var isUnverified = string.Equals(Claim("email_verified"), "false", StringComparison.OrdinalIgnoreCase);
        string?[] addresses = [isUnverified ? null : Claim("email"), Claim("preferred_username")];

        return new CompanyAccount(
            [.. addresses.OfType<string>().Select(address => address.Trim().ToLowerInvariant()).Where(address => address.Contains('@')).Distinct()],
            principal.FindAll("roles").Any(role => role.Value == ScrumMasterRole));
    }

    /// <summary>
    /// The session for the squad that has this person on its roster, or null when there is none. Somebody in several
    /// squads gets the preferred one.
    /// </summary>
    public async Task<TeamSession?> FindSessionAsync(IAppDbContext dbContext, Guid? preferredTeamId, CancellationToken cancellationToken = default)
    {
        // Nobody is signed in yet, so the filter by squad would hide everybody.
        var people = await dbContext.TeamMembers
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(member => member.IsActive && !member.IsDeleted && Emails.Contains(member.Email.ToLower()))
            .Join(
                dbContext.Teams.Where(team => team.IsActive && !team.IsDeleted),
                member => member.TeamId,
                team => (Guid?)team.Id,
                (member, team) => new { member.Id, member.Name, TeamId = team.Id, TeamName = team.Name })
            .ToListAsync(cancellationToken);

        // With the same address twice in a squad, nobody can tell whose 1:1 reviews to show.
        var person = people
            .GroupBy(candidate => candidate.TeamId)
            .Where(squad => squad.Count() == 1)
            .Select(squad => squad.Single())
            .OrderByDescending(candidate => candidate.TeamId == preferredTeamId)
            .ThenBy(candidate => candidate.TeamName)
            .FirstOrDefault();

        return person is null
            ? null
            : new TeamSession(person.TeamId, IsScrumMaster ? RoleType.ScrumMaster : RoleType.Developer, person.Name, MemberId: person.Id);
    }
}
