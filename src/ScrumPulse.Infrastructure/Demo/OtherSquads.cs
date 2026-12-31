namespace ScrumPulse.Infrastructure.Demo;

using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Persistence;
using static ScrumPulse.Domain.Enums.WorkItemType;

/// <summary>One squad to compare with, and one with nearly no data.</summary>
internal static class OtherSquads
{
    /// <summary>Small stories, quick reviews, nothing late.</summary>
    public static void AddSearch(AppDbContext dbContext, DemoCalendar calendar)
    {
        var squad = new DemoSquad(dbContext, calendar, "Search Squad", "Search and recommendations", "DEMO-SEARCH", firstPullRequest: 900);
        var wasp = squad.Member("Wasp", RoleType.ScrumMaster, "Onsite", "Europe/London");
        var antMan = squad.Member("Ant-Man", RoleType.Developer, "Onsite", "Europe/Stockholm");
        var scarletWitch = squad.Member("Scarlet Witch", RoleType.Developer, "Offshore", "Asia/Kolkata");
        var falcon = squad.Member("Falcon", RoleType.QaEngineer, "Offshore", "Asia/Kolkata");

        string[][] stories =
        [
            ["Search while typing", "Correct small typing errors", "Search by article number", "Show how many were found", "Empty the search field"],
            ["Filter by size", "Filter by colour", "Several filters at once", "Remove all filters", "Remember the filters"],
            ["Sort by price", "Sort by rating", "New articles first", "Hide what is sold out", "Say when something is back"],
            ["Others also bought", "What goes with this", "Seen before", "Hide a suggestion", "Suggestions in the basket"],
            ["Search with a photo", "Search by voice", "Search in a shop nearby", "Explain why this is suggested", "Faster first page of results"]
        ];

        foreach (var (index, titles) in stories.Index())
        {
            var sprintsAgo = stories.Length - 1 - index;
            var sprint = squad.Sprint($"Search {index + 7}", sprintsAgo, $"{titles[0]} and more", 19, 9);

            foreach (var (position, title) in titles.Index())
            {
                var (owner, reviewer) = position % 2 == 0 ? (antMan, scarletWitch) : (scarletWitch, antMan);
                var start = 1.1 + position / 2 * 2.5;
                var points = position == 0 ? 5 : position == 4 ? 3 : position + 1 == 4 ? 5 : 3;

                // The last ones of the running sprint are still on their way.
                if (sprintsAgo == 0 && position >= 3) squad.Started(sprint, UserStory, title, points, owner, 5.5 + position / 10.0, reviewer, position == 3 ? 6.4 : null);
                else squad.Finished(sprint, UserStory, title, points, owner, reviewer, start, start + 1.2, start + 1.5, start + 2.1);
            }

            var lastDay = sprintsAgo == 0 ? DemoCalendar.Today : DemoCalendar.SprintDays;
            for (var day = 1; day <= lastDay; day += 2) squad.Standup(sprint, day, 4, antMan, scarletWitch, falcon);

            squad.Blocker(sprint, "Search index is rebuilt too slowly", "New articles appear after an hour.", BlockerCategory.TechLeadArchitecture, antMan, calendar.At(sprintsAgo, 2.1), 1, resolved: calendar.At(sprintsAgo, 2.4), solution: "Only the changes are sent now.");
        }

        squad.Add(new KudosCard { SenderId = wasp.Id, ReceiverId = scarletWitch.Id, Badge = BadgeType.InnovationStar, Message = "Search by photo works on the first try.", CreatedAtUtc = calendar.At(0, 4) });
        squad.Add(new TechTalkLog { Topic = "What people really search for", PresenterId = antMan.Id, TalkDate = calendar.At(1, 5), DurationMinutes = 30 });
    }

    /// <summary>Started this week. Shows what ScrumPulse says when there is nothing to calculate with yet.</summary>
    public static void AddMobile(AppDbContext dbContext, DemoCalendar calendar)
    {
        var squad = new DemoSquad(dbContext, calendar, "Mobile Squad", "New app, first sprint", "DEMO-MOBILE", firstPullRequest: 0);
        squad.Member("Valkyrie", RoleType.ScrumMaster, "Onsite", "Europe/London");
        var starLord = squad.Member("Star-Lord", RoleType.Developer, "Offshore", "Asia/Kolkata");

        var sprint = squad.Add(new Sprint
        {
            Name = "Mobile 1",
            Goal = "The app opens and shows the shop",
            StartDate = calendar.Day(0, DemoCalendar.Today),
            EndDate = calendar.Day(0, DemoCalendar.Today + DemoCalendar.SprintDays - 1),
            CommittedStoryPoints = 0,
            DailyWorkingHours = 8
        });

        squad.Planned(null, UserStory, "Open the shop", 3, starLord).SprintId = sprint.Id;
        squad.Planned(null, UserStory, "Sign in with a finger", 5).SprintId = sprint.Id;

        // Belongs to nobody, so a Scrum Master can place him in the roster.
        dbContext.TeamMembers.Add(new TeamMember { Name = "Winter Soldier", Email = "winter.soldier@example.com", Role = RoleType.Developer, Avatar = "WS", Location = "Onsite", TimeZone = "Europe/London" });
    }
}
