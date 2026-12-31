namespace ScrumPulse.Infrastructure.Demo;

using System.Text.Json;
using ScrumPulse.Application.Common.Security;
using ScrumPulse.Application.Mapping;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Persistence;
using static ScrumPulse.Domain.Enums.WorkItemType;

/// <summary>
/// Builds a web shop checkout. It began with stories that were too large and slow reviews, got better, and has a
/// difficult sprint now.
/// </summary>
internal sealed class CheckoutSquad
{
    private readonly DemoSquad _squad;
    private readonly TeamMember _captainMarvel, _spiderMan, _ironMan, _hulk, _msMarvel, _blackWidow, _blackPanther, _nickFury;
    private readonly Sprint _sprint19, _sprint20, _sprint21, _sprint22, _sprint23, _sprint24;

    private CheckoutSquad(AppDbContext dbContext, DemoCalendar calendar)
    {
        _squad = new DemoSquad(dbContext, calendar, "Checkout Squad", "Payment and delivery of the web shop", "DEMO-CHECKOUT", firstPullRequest: 400);
        _squad.Team.DorChecklistJson = JsonSerializer.Serialize(MappingExtensions.DefaultDorCriteria);
        _squad.Team.DodChecklistJson = JsonSerializer.Serialize(MappingExtensions.DefaultDodCriteria
            .Append(new("dod-accessible", "Works with a keyboard and a screen reader", "Own rule of this squad", false)));

        _captainMarvel = _squad.Member(DemoData.ScrumMasterName, RoleType.ScrumMaster, "Offshore", "Asia/Kolkata");
        _spiderMan = _squad.Member("Spider-Man", RoleType.Developer, "Offshore", "Asia/Kolkata");
        _ironMan = _squad.Member("Iron Man", RoleType.Developer, "Onsite", "Europe/Berlin");
        _hulk = _squad.Member("Hulk", RoleType.Developer, "Offshore", "Asia/Kolkata");
        _msMarvel = _squad.Member("Ms. Marvel", RoleType.Developer, "Onsite", "Europe/London", wipLimit: 2);
        _blackWidow = _squad.Member("Black Widow", RoleType.QaEngineer, "Onsite", "Europe/Berlin", wipLimit: 4);
        _blackPanther = _squad.Member("Black Panther", RoleType.Cdl, "Onsite", "Europe/London");
        _nickFury = _squad.Member("Nick Fury", RoleType.ProductOwner, "Onsite", "Europe/London");

        _sprint19 = _squad.Sprint("Sprint 19", 5, "Customers can pay with a saved card", 32, 6, "Two stories are larger than anything we finished before.");
        _sprint20 = _squad.Sprint("Sprint 20", 4, "Checkout fits on one page", 32, 5, "Reviews took too long last time, and we commit the same again.");
        _sprint21 = _squad.Sprint("Sprint 21", 3, "Fewer customers leave at the payment step", 26, 7);
        _sprint22 = _squad.Sprint("Sprint 22", 2, "Customers can return an order themselves", 25, 8);
        _sprint23 = _squad.Sprint("Sprint 23", 1, "Pay later in three parts", 26, 8);
        _sprint24 = _squad.Sprint("Sprint 24", 0, "Refunds and invoices without a call to support", 38, 6, "More planned than last time, and Hulk is away from the fifth day.");
    }

    public static Team Add(AppDbContext dbContext, DemoCalendar calendar)
    {
        var checkout = new CheckoutSquad(dbContext, calendar);
        checkout.AddPastSprints();
        checkout.AddCurrentSprint();
        checkout.AddStandups();
        checkout.AddLeave();
        checkout.AddReviews();
        checkout.AddRetrospectives();
        checkout.AddKudos();
        checkout.AddTechHub();
        checkout.AddBoard();
        return checkout._squad.Team;
    }

    private void AddPastSprints()
    {
        // Large stories, reviews after two days, and nearly everything done on the last two days.
        _squad.Finished(_sprint19, UserStory, "Pay with a saved card", 8, _ironMan, _spiderMan, 1.2, 4.5, 7.0, 9.5);
        _squad.Finished(_sprint19, UserStory, "Show the cost of delivery before checkout", 5, _spiderMan, _ironMan, 1.3, 3.5, 5.8, 9.6);
        _squad.Finished(_sprint19, Bug, "Total is wrong with two vouchers", 3, _hulk, _spiderMan, 2.1, 3.4, 5.6, 9.2);
        _squad.Finished(_sprint19, UserStory, "Remember the delivery address", 2, _spiderMan, _hulk, 5.0, 6.0, 8.4, 10.3);
        _squad.Planned(_sprint19, UserStory, "Wrap an order as a gift", 5).Priority = PriorityLevel.Low;
        _squad.Planned(_sprint19, UserStory, "Pay on delivery", 8);
        _squad.Blocker(_sprint19, "No test cards from the bank", "The bank has to create them.", BlockerCategory.ThirdPartyApi, _ironMan, At(5, 2.2), 12, resolved: At(5, 4.1), solution: "The bank sent ten cards. We keep them in the wiki now.");
        _squad.Blocker(_sprint19, "Staging is down", "Nobody can test.", BlockerCategory.EnvironmentAccess, _blackWidow, At(5, 5.1), 3, resolved: At(5, 5.6), solution: "The certificate had expired.");

        _squad.Finished(_sprint20, UserStory, "Checkout on one page", 13, _hulk, _ironMan, 1.1, 6.0, 8.6, 10.4);
        _squad.Finished(_sprint20, UserStory, "Use a voucher in the basket", 5, _spiderMan, _ironMan, 1.2, 3.3, 6.2, 9.5);
        _squad.Finished(_sprint20, UserStory, "Explain why a card was declined", 3, _ironMan, _spiderMan, 3.2, 4.4, 6.6, 9.8, created: 3.0);
        _squad.Finished(_sprint20, Bug, "Payment page needs ten seconds on a phone", 2, _ironMan, _hulk, 5.1, 6.5, 8.3, 9.4, created: 5.0);
        _squad.Planned(_sprint20, UserStory, "Save the basket for later", 8);
        _squad.Blocker(_sprint20, "Who pays for the return?", "The terms say something else than the design.", BlockerCategory.ClientClarification, _spiderMan, At(4, 2.1), 10, resolved: At(4, 3.8), solution: "The customer pays, except when the item is broken.");
        _squad.PullRequest(_sprint20, "Try a second payment provider", _ironMan, _hulk, 4.2, ReviewStatusType.Closed, 6, 1, "Closed without merging. It would have cost more than it saves.");

        // From here on, reviews are done before lunch and stories are split.
        _squad.Finished(_sprint21, UserStory, "Pay without an account", 5, _ironMan, _spiderMan, 1.1, 2.6, 3.5, 4.6);
        _squad.Finished(_sprint21, UserStory, "Choose a time for the delivery", 5, _spiderMan, _hulk, 1.2, 3.1, 4.1, 5.5);
        _squad.Finished(_sprint21, UserStory, "See the steps that are left", 3, _hulk, _ironMan, 1.4, 2.5, 3.4, 5.1);
        _squad.Finished(_sprint21, UserStory, "Correct a wrong postcode", 3, _hulk, _spiderMan, 5.2, 6.1, 7.0, 8.2);
        _squad.Finished(_sprint21, Bug, "Button stays grey after a correction", 2, _ironMan, _hulk, 5.0, 5.6, 6.3, 7.4, created: 4.8);
        _squad.Finished(_sprint21, TechDebtSpike, "Remove the old payment page", 3, _ironMan, _spiderMan, 7.5, 8.4, 9.1, 10.2);
        _squad.Planned(_sprint21, UserStory, "Split the bill between two cards", 5);
        _squad.Blocker(_sprint21, "Key for staging has expired", "Every payment fails.", BlockerCategory.EnvironmentAccess, _hulk, At(3, 1.4), 2, resolved: At(3, 1.7), solution: "New key. A reminder is in the calendar.");
        _squad.Blocker(_sprint21, "Which countries at the start?", "Changes the texts and the tests.", BlockerCategory.ClientClarification, _spiderMan, At(3, 2.0), 9, resolved: At(3, 3.4), solution: "Germany, Sweden and the United Kingdom.");

        _squad.Finished(_sprint22, UserStory, "Return an order", 8, _spiderMan, _ironMan, 1.1, 3.4, 4.0, 5.6);
        _squad.Finished(_sprint22, UserStory, "Print a label for the parcel", 3, _hulk, _spiderMan, 1.3, 2.4, 3.0, 4.2);
        _squad.Finished(_sprint22, UserStory, "Follow the return", 5, _ironMan, _hulk, 1.2, 3.2, 3.8, 5.4);
        _squad.Finished(_sprint22, UserStory, "Say why something is sent back", 2, _hulk, _ironMan, 5.1, 5.6, 6.2, 7.3);
        _squad.Finished(_sprint22, UserStory, "Ship to a parcel locker", 5, _ironMan, _spiderMan, 6.0, 7.6, 8.2, 9.4);
        var fromProduction = _squad.Finished(_sprint22, Bug, "Two e-mails for one return", 2, _spiderMan, _hulk, 7.0, 7.4, 7.7, 8.3, created: 6.8);
        fromProduction.IsEscapedDefect = true;
        fromProduction.DefectRootCause = "The job ran on both servers.";
        _squad.Blocker(_sprint22, "Tax on gift cards", "Two answers from two departments.", BlockerCategory.ClientClarification, _spiderMan, At(2, 3.2), 9, resolved: At(2, 4.9), solution: "No tax until the card is used.");

        // Closed on the last day and opened again in the next sprint. The developer report counts it once.
        _squad.Finished(_sprint23, UserStory, "Pay in three parts", 8, _ironMan, _spiderMan, 1.1, 3.6, 4.2, 5.8);
        _squad.Finished(_sprint23, UserStory, "Reminder before the next part is due", 5, _spiderMan, _msMarvel, 1.2, 3.1, 3.6, 5.2);
        _squad.Finished(_sprint23, UserStory, "Check whether somebody may pay later", 5, _hulk, _ironMan, 1.4, 3.3, 3.9, 6.1);
        _squad.Finished(_sprint23, UserStory, "Show all open parts", 3, _msMarvel, _spiderMan, 2.0, 3.5, 4.1, 5.5);
        _squad.Finished(_sprint23, Bug, "Date is shown in the wrong order", 2, _msMarvel, _hulk, 5.6, 6.0, 6.3, 7.1, created: 5.2);
        _squad.Finished(_sprint23, UserStory, "Refund a part of an order", 5, _spiderMan, _ironMan, 6.0, 8.0, 8.5, 10.6);
        _squad.Blocker(_sprint23, "Where do we keep open payments?", "In our database or at the provider.", BlockerCategory.TechLeadArchitecture, _ironMan, At(1, 2.2), 9, resolved: At(1, 3.6), solution: "At the provider. We only keep the reference.");
    }

    private void AddCurrentSprint()
    {
        _squad.Finished(_sprint24, UserStory, "Try a failed payment again", 5, _spiderMan, _ironMan, 1.1, 2.4, 2.9, 4.3).Priority = PriorityLevel.High;
        _squad.Finished(_sprint24, UserStory, "Refund a part of an order", 5, _spiderMan, _ironMan, 2.2, 3.1, 3.6, 5.2);

        var rounding = _squad.Finished(_sprint24, Bug, "Prices in kronor are rounded wrongly", 3, _ironMan, _spiderMan, 1.3, 1.9, 2.3, 3.2, created: 1.2);
        rounding.Priority = PriorityLevel.High;
        rounding.IsEscapedDefect = true;
        rounding.DefectRootCause = "No test with a currency without decimals.";
        rounding.DodStagingVerified = false;

        var library = _squad.Started(_sprint24, TechDebtSpike, "Update the payment library", 3, _ironMan, 5.1, _msMarvel, 5.6, 6.2, merged: 6.3);
        library.Priority = PriorityLevel.Medium;

        _squad.Started(_sprint24, UserStory, "Pay with a phone in one step", 5, _ironMan, 3.3, _spiderMan, 5.2, 6.4);
        _squad.Started(_sprint24, UserStory, "Show the parts on the product page", 5, _msMarvel, 2.1, _spiderMan, 4.5, 5.0, 5.1, testing: 5.3);

        var refund = _squad.Started(_sprint24, UserStory, "Refund to a gift card", 8, _spiderMan, 2.4, _hulk, pullRequest: 3.6);
        refund.Priority = PriorityLevel.High;

        // The story is not counted in the developer report, its tasks are.
        var invoice = _squad.Started(_sprint24, UserStory, "Pay by invoice as a company", 8, _ironMan, 2.5);
        invoice.Priority = PriorityLevel.Critical;
        var service = _squad.Finished(_sprint24, TaskPbi, "Service that creates the invoice", 3, _ironMan, _msMarvel, 2.5, 4.0, 4.4, 5.0);
        var document = _squad.Started(_sprint24, TaskPbi, "Invoice as a PDF", 2, _msMarvel, 5.4);
        foreach (var task in new[] { service, document })
        {
            task.ParentKey = invoice.Key;
            task.ParentType = invoice.Type;
        }

        var duplicate = _squad.Started(_sprint24, Bug, "Confirmation is sent twice", 3, _msMarvel, 6.1, created: 5.8);
        duplicate.Priority = PriorityLevel.Critical;
        duplicate.EstimatedHours = null;

        _squad.Planned(_sprint24, UserStory, "Cancel an order within an hour", 13, created: 4.0);
        _squad.Planned(_sprint24, TechDebtSpike, "Keep a record of checks against fraud", 3, _hulk);
        var pickUp = _squad.Planned(_sprint24, UserStory, "Choose a shop for the pick-up", 5, created: 5.0);
        pickUp.DorAcceptanceCriteriaDefined = false;
        pickUp.DorDependenciesIdentified = false;

        _squad.Planned(null, UserStory, "Give a gift card to somebody", 5);
        _squad.Planned(null, UserStory, "Pay with points", 8);
        _squad.Planned(null, TechDebtSpike, "Tests for every country", 5);

        _squad.PullRequest(_sprint24, "Shorter texts on the payment page", _msMarvel, _ironMan, 5.5, ReviewStatusType.ChangesRequested, 9, 7, "Themes: NamingAndReadability, TestCoverage");

        _squad.Blocker(_sprint24, "No access to the new test database", "The refund cannot be tested.", BlockerCategory.EnvironmentAccess, _blackWidow, At(0, 2.1), 4, resolved: At(0, 2.5), solution: "Access is part of the start list for new people now.");
        _squad.Blocker(_sprint24, "May a refund go to a gift card?", "Legal has to confirm it. Asked twice, no answer.", BlockerCategory.ClientClarification, _spiderMan, At(0, 4.1), 14, refund);
        _squad.Blocker(_sprint24, "The invoice service refuses every call", "Their test system has been down since this morning.", BlockerCategory.ThirdPartyApi, _ironMan, _squad.Calendar.HoursAgo(3), 3, invoice);
    }

    private void AddStandups()
    {
        TeamMember[] before = [_spiderMan, _ironMan, _hulk, _blackWidow];
        TeamMember[] now = [.. before, _msMarvel];

        foreach (var (sprint, mood) in new[] { (_sprint19, 3), (_sprint20, 2), (_sprint21, 3), (_sprint22, 4) })
        {
            foreach (var day in new[] { 2, 5, 8 }) _squad.Standup(sprint, day, mood, before);
        }

        for (var day = 1; day <= DemoCalendar.SprintDays; day++) _squad.Standup(_sprint23, day, 4, now);

        // Hulk is on leave from day five. Iron Man missed day three without being away.
        for (var day = 1; day <= DemoCalendar.Today; day++)
        {
            _squad.Standup(_sprint24, day, 3, now.Where(person => !(person == _hulk && day >= 5) && !(person == _ironMan && day == 3) && !(person == _blackWidow && day == 4)));
        }
    }

    private void AddLeave()
    {
        Leave(_hulk, 0, 5, 12, LeaveCategory.PrivilegeLeave, "Family visit");
        Leave(_spiderMan, 0, 3, 3, LeaveCategory.PlannedTimeOff, "Appointment", LeaveSlotType.FirstHalf);
        Leave(_blackWidow, 0, 4, 4, LeaveCategory.SickLeave, "Leave");
        Leave(_msMarvel, 0, 9, 9, LeaveCategory.PrivilegeLeave, "Moving house").IsApproved = false;
        Leave(_ironMan, 0, 12, 14, LeaveCategory.PlannedTimeOff, "Short trip");
        Leave(_spiderMan, 2, 9, 10, LeaveCategory.PrivilegeLeave, "Wedding of a friend");
        Leave(_ironMan, 3, 3, 3, LeaveCategory.CompensatoryOff, "Worked on a Saturday", LeaveSlotType.SecondHalf);
        Leave(_blackPanther, 4, 2, 6, LeaveCategory.Unpaid, "Course");

        // Hulk is on leave on that day, so it must not count twice.
        Holiday(0, 10, "Regional holiday", _hulk.Location);
        Holiday(-1, 3, "Day of the company");
    }

    private void Holiday(int sprintsAgo, int day, string name, string location = "") => _squad.Add(new PublicHoliday
    {
        Date = DateOnly.FromDateTime(_squad.Calendar.Day(sprintsAgo, day)),
        Name = name,
        Location = location
    });

    private TeamLeave Leave(TeamMember person, int sprintsAgo, int from, int to, LeaveCategory type, string reason, LeaveSlotType slot = LeaveSlotType.FullDay) => _squad.Add(new TeamLeave
    {
        TeamMemberId = person.Id,
        StartDate = _squad.Calendar.Day(sprintsAgo, from),
        EndDate = _squad.Calendar.Day(sprintsAgo, to),
        LeaveType = type,
        LeaveSlot = slot,
        Reason = reason,
        Location = person.Location
    });

    private void AddReviews()
    {
        _squad.Add(new MemberSignInCode { TeamMemberId = _spiderMan.Id, CodeHash = SignInCode.Hash(DemoData.PersonalCode) });

        // Spider-Man is rated better and is less happy each month. The figures of the sprint do not show that.
        Review(_spiderMan, 2, 4, 5, "Finished the voucher story alone and helped Hulk.", "Reliable, asks early.", "I like the topic.", "Pair with Hulk on the large story", "Lead a refinement");
        Review(_spiderMan, 1, 5, 4, "Took over the returns and explained them to the client.", "Our first contact for returns.", "Good month. Many questions from other squads.", "Hand over the support questions", "Present returns at a tech talk");
        Review(_spiderMan, 0, 5, 2, "Finishes whatever he starts.", "We rely on him for everything about refunds.", "I am tired. Everybody asks me, and I work in the evening.", "Iron Man takes over refunds with him. No questions from other squads for two weeks", "One topic at a time");

        Review(_ironMan, 1, 3, 4, "Fast, but his pull requests are large.", "Good ideas for the payment provider.", "I want to learn more about testing.", "Pull requests with one topic each", "Write the tests first for one story");
        Review(_ironMan, 0, 4, 4, "His pull requests are half as large as before.", "Clear answers in the demo.", "Small pull requests are reviewed on the same day.", "Show the others how he splits his work", "Update the payment library");

        Review(_hulk, 1, 4, 4, "Asks for help earlier than before.", "", "The large story was hard.", "Split stories together before the sprint", "Finish one story in the first week");
        Review(_msMarvel, 0, 4, 5, "Arrived two sprints ago and already works alone.", "", "Everybody helps me.", "A second person for each area", "Do a first release");
        Review(_blackWidow, 0, 5, 3, "Finds problems before the client does.", "Very thorough.", "Everything comes to me on the last two days.", "Stories go to testing one by one", "Automate the checks for payments");
    }

    private void Review(TeamMember person, int monthsAgo, int rating, int happiness, string scrumMaster, string client, string self, string actions, string goals) => _squad.Add(new Monthly1on1Feedback
    {
        TeamMemberId = person.Id,
        MonthYear = _squad.Calendar.Month(monthsAgo),
        ScrumMasterFeedback = scrumMaster,
        CdlFeedback = person == _spiderMan && monthsAgo == 0 ? "Ready for more responsibility, but not for more work." : string.Empty,
        ClientFeedback = client,
        SelfReflection = self,
        SmRating = rating,
        HappinessIndex = happiness,
        ActionItems = actions,
        NextMonthGoals = goals,
        CreatedAtUtc = _squad.Calendar.Review(monthsAgo)
    });

    private void AddRetrospectives()
    {
        Card(_sprint20, RetroCategory.DidntGoWell, "Reviews take two days", _spiderMan, 5);
        Card(_sprint20, RetroCategory.DidntGoWell, "One story filled the whole sprint", _hulk, 4);
        Card(_sprint20, RetroCategory.Ideas, "Everybody reviews before lunch", _ironMan, 5);
        Card(_sprint23, RetroCategory.WentWell, "Everything we promised was done", _captainMarvel, 4);
        Card(_sprint23, RetroCategory.WentWell, "Reviews on the same day", _msMarvel, 3);
        Card(_sprint23, RetroCategory.DidntGoWell, "I don't dare to say when it is too much", null, 3);
        Card(_sprint23, RetroCategory.DidntGoWell, "Refund was closed although a part was missing", _blackWidow, 2);
        Card(_sprint23, RetroCategory.Ideas, "Test on a real phone once a week", _blackWidow, 2);
        Card(_sprint23, RetroCategory.ActionItem, "Close a story only when the client has seen it", _nickFury, 3);
        Card(_sprint24, RetroCategory.DidntGoWell, "We wait for legal again", _spiderMan, 2);
        Card(_sprint24, RetroCategory.WentWell, "Payment works again after an error", _ironMan, 1);

        Action(_sprint20, "Reviews before lunch, every day", _ironMan, 3, 1, isDone: true);
        Action(_sprint20, "No story above 8 points without splitting it", _captainMarvel, 3, 5, isDone: true);
        Action(_sprint23, "Name one person at legal we can call", _blackPanther, 0, 4, isDone: false);
        Action(_sprint23, "Iron Man learns the refunds", _ironMan, 0, 9, isDone: false);
        Action(_sprint23, "Buy a phone for testing", _captainMarvel, 0, 6, isDone: true);
    }

    private void Card(Sprint sprint, RetroCategory category, string content, TeamMember? author, int votes) => _squad.Add(new RetroCard
    {
        SprintId = sprint.Id,
        Category = category,
        Content = content,
        AuthorId = author?.Id,
        IsAnonymous = author is null,
        UpvotesCount = votes
    });

    private void Action(Sprint sprint, string title, TeamMember person, int dueSprintsAgo, int dueDay, bool isDone) => _squad.Add(new RetroActionItem
    {
        SprintId = sprint.Id,
        Title = title,
        AssigneeId = person.Id,
        DueDate = _squad.Calendar.Day(dueSprintsAgo, dueDay),
        IsCompleted = isDone
    });

    private void AddKudos()
    {
        Kudos(_hulk, _ironMan, BadgeType.TeamPlayer, "Thank you for splitting the large story with me.", 3, 6, new { thumbsUp = 4, heart = 1 });
        Kudos(_nickFury, _spiderMan, BadgeType.ClientShoutout, "The client called the returns the easiest they have seen.", 2, 8, new { thumbsUp = 6, zap = 2, heart = 3 });
        Kudos(_captainMarvel, _blackWidow, BadgeType.QualityGuardian, "Found the wrong tax before anybody paid it.", 1, 4, new { thumbsUp = 3 });
        Kudos(_spiderMan, _msMarvel, BadgeType.InnovationStar, "Your list of open parts is easier than my idea.", 1, 8, new { heart = 2 });
        Kudos(_blackPanther, _ironMan, BadgeType.ProblemSolver, "One hour from the call to the fix of the prices.", 0, 3, new { zap = 5 });
        Kudos(_ironMan, _spiderMan, BadgeType.GoalCrusher, "Two refund stories in one week.", 0, 6, new { });
    }

    private void Kudos(TeamMember from, TeamMember to, BadgeType badge, string message, int sprintsAgo, double day, object reactions) => _squad.Add(new KudosCard
    {
        SenderId = from.Id,
        ReceiverId = to.Id,
        Badge = badge,
        Message = message,
        ReactionEmojisJson = JsonSerializer.Serialize(reactions),
        CreatedAtUtc = At(sprintsAgo, day)
    });

    private void AddTechHub()
    {
        Debt("Two ways to calculate a price", "One of them rounds differently.", TechDebtSeverity.Critical, 24, TechDebtStatus.Planned, _ironMan, _sprint24);
        Debt("Payment library is two versions behind", "The old version gets no security updates from March on.", TechDebtSeverity.High, 12, TechDebtStatus.InProgress, _ironMan, _sprint24);
        Debt("Test data is created by hand", "Costs QA half a day in each sprint.", TechDebtSeverity.Medium, 16, TechDebtStatus.Identified, null, null);
        Debt("Old payment page", "Nobody used it any more.", TechDebtSeverity.Medium, 10, TechDebtStatus.Resolved, _ironMan, _sprint21);
        Debt("Texts are in the code", "Only matters when we add another language.", TechDebtSeverity.Low, 20, TechDebtStatus.Deferred, null, null);

        Talk("Small pull requests", _ironMan, 2, 4, 30, "One topic each. Reviewed four times as fast.");
        Talk("How a return works", _spiderMan, 1, 9, 45, "From the click to the money. With the parts that can fail.");
        Talk("Testing payments without real money", _blackWidow, 0, 5, 20, null);
    }

    private void Debt(string title, string description, TechDebtSeverity severity, int hours, TechDebtStatus status, TeamMember? person, Sprint? sprint) => _squad.Add(new TechDebtItem
    {
        Title = title,
        Description = description,
        Severity = severity,
        EstimatedHours = hours,
        Status = status,
        AssigneeId = person?.Id,
        PayoffSprintId = sprint?.Id
    });

    private void Talk(string topic, TeamMember person, int sprintsAgo, double day, int minutes, string? takeaways) => _squad.Add(new TechTalkLog
    {
        Topic = topic,
        PresenterId = person.Id,
        TalkDate = At(sprintsAgo, day),
        DurationMinutes = minutes,
        KeyTakeaways = takeaways
    });

    private void AddBoard() => _squad.Add(new BoardConnection
    {
        OrganizationUrl = "https://dev.azure.com/example-shop",
        ProjectName = "Web Shop",
        TeamOrAreaPath = @"Web Shop\Checkout",
        // Never read, the board of the demo is made up.
        EncryptedCredential = "demo",
        ContentPolicy = ContentSensitivityPolicy.RedactedTitles,
        LastSyncStatus = "Connection verified"
    });

    private DateTime At(int sprintsAgo, double day) => _squad.Calendar.At(sprintsAgo, day);
}
