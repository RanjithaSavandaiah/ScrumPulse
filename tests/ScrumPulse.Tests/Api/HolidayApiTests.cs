namespace ScrumPulse.Tests.Api;

using System.Net;
using System.Net.Http.Json;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using Xunit;

/// <summary>Public holidays, and what they change in the figures.</summary>
public class HolidayApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/holidays";
    private static readonly DateOnly RepublicDay = new(2027, 1, 26);

    private static Task<HttpResponseMessage> Add(HttpClient client, string? location, params HolidayEntry[] days) =>
        client.PostAsJsonAsync(Url, new AddHolidaysRequest(days, location), ApiFactory.Json);

    [Fact]
    public async Task ALead_EntersTheHolidays_AndTheWholeSquadSeesThem()
    {
        var squad = await factory.CreateSquadAsync();
        var other = await factory.CreateSquadAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await Add(squad.Member, null, new HolidayEntry(RepublicDay, "Republic Day"))).StatusCode);
        var added = await (await Add(squad.Lead, " Bangalore ", new(new(2027, 8, 15), "Independence Day"), new(RepublicDay, " Republic Day "))).ReadAsync<List<PublicHolidayDto>>();
        await Add(squad.Lead, null, new HolidayEntry(RepublicDay, "Closed"));

        var seen = await squad.Member.GetAsync<List<PublicHolidayDto>>(Url);
        Assert.Equal(
            [(RepublicDay, "Closed", ""), (RepublicDay, "Republic Day", "Bangalore"), (new(2027, 8, 15), "Independence Day", "Bangalore")],
            seen.Select(holiday => (holiday.Date, holiday.Name, holiday.Location)));
        Assert.Empty(await other.Lead.GetAsync<List<PublicHolidayDto>>(Url));

        Assert.Equal(HttpStatusCode.Forbidden, (await squad.Member.DeleteAsync($"{Url}/{added[0].Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Lead.DeleteAsync($"{Url}/{added[0].Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await squad.Lead.DeleteAsync($"{Url}/{added[0].Id}")).StatusCode);
        Assert.Equal(2, (await squad.Member.GetAsync<List<PublicHolidayDto>>(Url)).Count);
    }

    [Fact]
    public async Task AddingAListAgain_CorrectsTheNames()
    {
        var squad = await factory.CreateSquadAsync();
        await Add(squad.Lead, "Oslo", new HolidayEntry(RepublicDay, "Mistake"));

        await Add(squad.Lead, "oslo", new HolidayEntry(RepublicDay, "Corrected"), new HolidayEntry(RepublicDay, "Twice in the list"));

        var holiday = Assert.Single(await squad.Lead.GetAsync<List<PublicHolidayDto>>(Url));
        Assert.Equal("Corrected", holiday.Name);
    }

    [Fact]
    public async Task HolidaysThatMakeNoSense_AreRefused()
    {
        var squad = await factory.CreateSquadAsync();

        foreach (var response in new[]
        {
            await Add(squad.Lead, null),
            await Add(squad.Lead, null, new HolidayEntry(RepublicDay, "")),
            await Add(squad.Lead, null, new HolidayEntry(new(27, 1, 26), "Year with two digits")),
            await Add(squad.Lead, new string('x', 51), new HolidayEntry(RepublicDay, "Far away"))
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Fact]
    public async Task AHoliday_LowersTheCapacityOfItsLocation_AndIsNotLeaveAsWell()
    {
        var squad = await factory.CreateSquadAsync();
        var anna = new TeamMember { Name = "Anna", Email = "anna@example.com", Role = RoleType.Developer, Location = "Bangalore", TeamId = squad.Id };
        await squad.SaveAsync(anna);
        await squad.AddMemberAsync("Bob");
        var sprint = await squad.AddSprintAsync();
        DateTime[] weekdays = [.. Enumerable.Range(0, 7).Select(day => sprint.StartDate.AddDays(day)).Where(day => WorkingHoursCalculator.IsWorkingDay(day.DayOfWeek))];
        var before = await squad.Member.GetAsync<SprintCapacityDto>($"/api/leaves/capacity/{sprint.Id}");
        await squad.SaveAsync(new TeamLeave { TeamMemberId = anna.Id, StartDate = weekdays[0], EndDate = weekdays[2], Reason = "Trip" });

        await Add(squad.Lead, null, new HolidayEntry(DateOnly.FromDateTime(weekdays[0]), "For all"));
        await Add(squad.Lead, "bangalore", new HolidayEntry(DateOnly.FromDateTime(weekdays[1]), "Regional"));

        var after = await squad.Member.GetAsync<SprintCapacityDto>($"/api/leaves/capacity/{sprint.Id}");
        Assert.Equal(before.TotalWorkingDays - 1, after.TotalWorkingDays);
        Assert.Equal(
            [("Anna", before.TotalWorkingDays - 2, 2, 1d), ("Bob", before.TotalWorkingDays - 1, 1, 0d)],
            after.MemberBreakdown.OrderBy(member => member.MemberName).Select(member => (member.MemberName, member.WorkingDays, member.HolidayDays, member.LeaveDays)));
        Assert.Equal(1, Assert.Single(await squad.Member.GetAsync<List<TeamLeaveDto>>("/api/leaves")).TotalDays);
    }

    [Theory]
    [InlineData(LeaveSlotType.FullDay, 0)]
    [InlineData(LeaveSlotType.FirstHalf, 0)]
    public void LeaveOnAHoliday_CostsNothing(LeaveSlotType slot, double expected)
    {
        var day = new DateTime(2027, 1, 26);
        var leave = new TeamLeave { StartDate = day, EndDate = day, LeaveSlot = slot };

        Assert.Equal(expected, leave.CountDays(new HashSet<DateOnly> { RepublicDay }));
        Assert.True(leave.CountDays() > 0);
    }

    [Fact]
    public void NobodyWorks_OnlyWhenEveryLocationHasTheDayOff()
    {
        PublicHoliday Holiday(int day, string location) => new() { Date = new(2027, 1, day), Location = location };
        var calendar = new HolidayCalendar([Holiday(1, ""), Holiday(5, "Oslo"), Holiday(6, "Oslo"), Holiday(6, "Bangalore")]);

        int[] DaysOff(params string[] locations) => [.. calendar.DaysOffAtAll(locations).Select(date => date.Day).Order()];

        Assert.Equal([1, 6], DaysOff("Oslo", "Bangalore"));
        Assert.Equal([1, 5, 6], DaysOff("oslo"));
        Assert.Equal([1], DaysOff());
    }
}
