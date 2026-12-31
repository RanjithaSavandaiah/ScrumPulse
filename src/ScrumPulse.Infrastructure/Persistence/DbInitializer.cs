namespace ScrumPulse.Infrastructure.Persistence;

using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.CQRS.Teams;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using System.Text.RegularExpressions;

using Microsoft.Extensions.Logging;

public static class DbInitializer
{
    /// <summary>Hash of the old demo code, which is still in the git history.</summary>
    private const string RetiredJoinCodeHash = "2ACDAB857C2D09CB4421461D956094D322C06D505B655A0C83C29B3261747380";

    /// <summary>Nobody can own a .example address.</summary>
    private static readonly string[] DemoEmails =
        ["sm@scrumpulse.example", "dev1@scrumpulse.example", "dev2@scrumpulse.example", "qa@scrumpulse.example"];

    /// <summary>Older versions saved this link when nobody had entered a pull request.</summary>
    private const string InventedPullRequestUrl = "https://github.com/ScrumPulse/pulls/101";
    private const string InventedActionItems = "Maintain focus on DoD quality checks and architectural mentoring";
    private const string InventedGoals = "Lead architectural spike for distributed cloud streaming";

    /// <summary>The old code is in the git history, so it must not work any more.</summary>
    private static async Task ReplaceRetiredJoinCodeAsync(AppDbContext context, string? demoJoinCode, ILogger? logger)
    {
        foreach (var team in await context.Teams.IgnoreQueryFilters().ToListAsync())
        {
            if (Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(team.JoinCode))) == RetiredJoinCodeHash)
            {
                team.JoinCode = await NewJoinCodeAsync(context, demoJoinCode, team.Name, logger);
                await context.SaveChangesAsync();
            }
        }
    }

    private static async Task<string> NewJoinCodeAsync(AppDbContext context, string? configured, string squad, ILogger? logger)
    {
        // The app converts codes to capitals.
        var chosen = configured?.Trim().ToUpperInvariant();
        if (!string.IsNullOrEmpty(chosen) && !await context.Teams.IgnoreQueryFilters().AnyAsync(team => team.JoinCode == chosen)) return chosen;

        var code = await SquadJoinCode.GenerateUnusedAsync(context, CancellationToken.None);
        // Otherwise nobody would know the code.
        logger?.LogWarning("The join code of squad {Squad} is now {JoinCode}. It can be changed on the Team Roster page.", squad, code);
        return code;
    }

    /// <param name="demoJoinCode">Join code of the sample squad. A random one is used and logged when it is missing.</param>
    public static async Task SeedAsync(AppDbContext context, bool seedDemoData = false, ILogger? logger = null, string? demoJoinCode = null)
    {
        await ReplaceRetiredJoinCodeAsync(context, demoJoinCode, logger);

        // Older versions created this squad. Its members move to one that still exists.
        var legacyCoreSquads = await context.Teams
            .Where(candidate => candidate.Slug == "core-engineering" || candidate.Name == "Core Engineering Squad")
            .ToListAsync();
        if (legacyCoreSquads.Count > 0)
        {
            var legacyIds = legacyCoreSquads.Select(candidate => candidate.Id).ToList();
            var remainingTeams = await context.Teams.Where(candidate => candidate.IsActive && !legacyIds.Contains(candidate.Id)).ToListAsync();
            var targetSquad = remainingTeams.FirstOrDefault(candidate => candidate.Slug.Contains("fikacoders") || candidate.Name.Contains("Fikacoders", StringComparison.OrdinalIgnoreCase))
                ?? remainingTeams.FirstOrDefault();
            var membersLinked = await context.TeamMembers
                .Where(candidate => candidate.TeamId.HasValue && legacyIds.Contains(candidate.TeamId.Value))
                .ToListAsync();
            foreach (var currentMember in membersLinked)
            {
                currentMember.TeamId = targetSquad?.Id;
            }
            context.Teams.RemoveRange(legacyCoreSquads);
            await context.SaveChangesAsync();
        }

        // Older versions put the role behind the name.
        var existingMembers = await context.TeamMembers.ToListAsync();
        foreach (var member in existingMembers)
        {
            var cleanedName = Regex.Replace(member.Name, @"\s*\([^)]*\)", "").Trim();
            if (cleanedName != member.Name && !string.IsNullOrWhiteSpace(cleanedName))
            {
                member.Name = cleanedName;
            }
        }

        var inventedPullRequests = await context.WorkItems
            .IgnoreQueryFilters()
            .Where(item => item.PrUrl == InventedPullRequestUrl)
            .ToListAsync();
        foreach (var item in inventedPullRequests)
        {
            item.PrUrl = null;
            if (item.PrNumber == "#101") item.PrNumber = null;
        }

        // Older versions filled in agreements nobody had made.
        var inventedAgreements = await context.Monthly1on1Feedbacks
            .IgnoreQueryFilters()
            .Where(feedback => feedback.ActionItems == InventedActionItems || feedback.NextMonthGoals == InventedGoals)
            .ToListAsync();
        foreach (var feedback in inventedAgreements)
        {
            if (feedback.ActionItems == InventedActionItems) feedback.ActionItems = string.Empty;
            if (feedback.NextMonthGoals == InventedGoals) feedback.NextMonthGoals = string.Empty;
        }

        // Earlier versions added demo members in production too. They are hidden here.
        if (!seedDemoData)
        {
            var legacyDemoMembers = await context.TeamMembers
                .Where(candidate => DemoEmails.Contains(candidate.Email))
                .ToListAsync();

            if (legacyDemoMembers.Count > 0)
            {
                foreach (var member in legacyDemoMembers)
                {
                    member.IsDeleted = true;
                    member.IsActive = false;
                }
            }
        }
        else
        {
            var demoTeam = await context.Teams.OrderBy(team => team.CreatedAtUtc).FirstOrDefaultAsync();
            if (demoTeam == null)
            {
                demoTeam = new Team
                {
                    Name = "Fikacoders",
                    Slug = "fikacoders",
                    Description = "Primary Engineering Squad",
                    JoinCode = await NewJoinCodeAsync(context, demoJoinCode, "Fikacoders", logger),
                    IsActive = true
                };
                context.Teams.Add(demoTeam);
                await context.SaveChangesAsync();
            }

            // Nobody is signed in yet, so the squad filter would hide everything.
            if (!await context.Sprints.IgnoreQueryFilters().AnyAsync())
            {
                var now = DateTime.UtcNow;
                var sprint = new Sprint
                {
                    Name = "Sprint 1",
                    StartDate = now.AddDays(-7),
                    EndDate = now.AddDays(7),
                    Goal = "Customers can pay by invoice",
                    IsActive = true,
                    CommittedStoryPoints = 40,
                    TeamId = demoTeam.Id
                };
                context.Sprints.Add(sprint);
                await context.SaveChangesAsync();
            }

            var softDeletedDemoMembers = await context.TeamMembers
                .IgnoreQueryFilters()
                .Where(candidate => DemoEmails.Contains(candidate.Email))
                .ToListAsync();

            if (softDeletedDemoMembers.Count > 0)
            {
                foreach (var member in softDeletedDemoMembers)
                {
                    member.IsDeleted = false;
                    member.IsActive = true;
                    if (member.TeamId == null) member.TeamId = demoTeam.Id;
                }
            }
            else if (!await context.TeamMembers.IgnoreQueryFilters().AnyAsync())
            {
                var scrumMaster = new TeamMember { TeamId = demoTeam.Id, Name = "Scrum Master", Email = "sm@scrumpulse.example", Role = RoleType.ScrumMaster, Location = "Offshore", Avatar = "SM", ActiveWipLimit = 5 };
                var dev1 = new TeamMember { TeamId = demoTeam.Id, Name = "Developer 1", Email = "dev1@scrumpulse.example", Role = RoleType.Developer, Location = "Offshore", Avatar = "D1", ActiveWipLimit = 3 };
                var dev2 = new TeamMember { TeamId = demoTeam.Id, Name = "Developer 2", Email = "dev2@scrumpulse.example", Role = RoleType.Developer, Location = "Offshore", Avatar = "D2", ActiveWipLimit = 3 };
                var qa1 = new TeamMember { TeamId = demoTeam.Id, Name = "QA Engineer", Email = "qa@scrumpulse.example", Role = RoleType.QaEngineer, Location = "Offshore", Avatar = "QA", ActiveWipLimit = 4 };

                context.TeamMembers.AddRange(scrumMaster, dev1, dev2, qa1);
            }
        }

        await context.SaveChangesAsync();
    }
}
