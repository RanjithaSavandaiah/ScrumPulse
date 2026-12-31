namespace ScrumPulse.Infrastructure.Demo;

using ScrumPulse.Domain.Entities;
using ScrumPulse.Infrastructure.Persistence;

/// <summary>
/// Three made-up squads that each show something else: one with every kind of problem, one where all goes well, and one
/// that has just started. What to look at is described in the guide of the demo.
/// </summary>
public static class DemoData
{
    public const string ScrumMasterName = "Captain Marvel";

    /// <summary>Signs in as Spider-Man, whose reviews have the most to show.</summary>
    public const string PersonalCode = "DEMO-WEBS-R234-5678";

    /// <returns>The squad a demo starts with.</returns>
    public static Team AddTo(AppDbContext dbContext, DateTime now)
    {
        var calendar = new DemoCalendar(now);

        var checkout = CheckoutSquad.Add(dbContext, calendar);
        OtherSquads.AddSearch(dbContext, calendar);
        OtherSquads.AddMobile(dbContext, calendar);

        return checkout;
    }
}
