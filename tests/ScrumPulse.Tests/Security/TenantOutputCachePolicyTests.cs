namespace ScrumPulse.Tests.Security;

using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OutputCaching;
using ScrumPulse.Api.Security;
using ScrumPulse.Application.Common.Security;
using ScrumPulse.Domain.Common;
using Xunit;

public class TenantOutputCachePolicyTests
{
    private static readonly Guid TeamId = Guid.NewGuid();

    private static OutputCacheContext Context(bool authenticated = true, string method = "GET", string path = "/api/workitems")
    {
        var http = new DefaultHttpContext();
        http.Request.Method = method;
        http.Request.Path = path;
        if (authenticated)
        {
            http.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ScrumPulseClaimTypes.TeamId, TeamId.ToString())], "test"));
        }

        return new OutputCacheContext { HttpContext = http };
    }

    [Fact]
    public async Task Anonymous_DisablesCaching()
    {
        var context = Context(authenticated: false);

        await new TenantOutputCachePolicy().CacheRequestAsync(context, default);

        Assert.False(context.EnableOutputCaching);
    }

    [Fact]
    public async Task TeamsEndpoint_DisablesCaching()
    {
        var context = Context(path: "/api/teams/list");

        await new TenantOutputCachePolicy().CacheRequestAsync(context, default);

        Assert.False(context.EnableOutputCaching);
    }

    [Theory]
    [InlineData("GET", true)]
    [InlineData("HEAD", true)]
    [InlineData("POST", false)]
    public async Task Authenticated_KeysByTeam_AndCachesReadsOnly(string method, bool cacheable)
    {
        var context = Context(method: method);

        await new TenantOutputCachePolicy(TimeSpan.FromSeconds(30)).CacheRequestAsync(context, default);

        Assert.True(context.EnableOutputCaching);
        Assert.Equal(TimeSpan.FromSeconds(30), context.ResponseExpirationTimeSpan);
        Assert.Equal(cacheable, context.AllowCacheLookup);
        Assert.Equal(cacheable, context.AllowCacheStorage);
        Assert.False(context.AllowLocking);
        Assert.StartsWith($"team:{TeamId}", context.CacheVaryByRules.CacheKeyPrefix);
    }

    [Fact]
    public async Task PrivilegedResponses_AreNotSharedWithTheRestOfTheSquad()
    {
        Assert.NotEqual(await KeyFor("ScrumMaster"), await KeyFor("Developer"));
        Assert.Equal(await KeyFor("Developer"), await KeyFor("QaEngineer"));

        static async Task<string?> KeyFor(string role)
        {
            var context = Context();
            ((ClaimsIdentity)context.HttpContext.User.Identity!).AddClaim(new Claim(ScrumPulseClaimTypes.TeamRole, role));
            await new TenantOutputCachePolicy().CacheRequestAsync(context, default);
            return context.CacheVaryByRules.CacheKeyPrefix;
        }
    }

    [Fact]
    public async Task DefaultConstructor_UsesFifteenSeconds()
    {
        var context = Context();

        await new TenantOutputCachePolicy().CacheRequestAsync(context, default);

        Assert.Equal(TimeSpan.FromSeconds(15), context.ResponseExpirationTimeSpan);
    }

    [Fact]
    public async Task ServeFromCache_IsNoOp()
    {
        var context = Context();
        context.AllowCacheStorage = true;

        await new TenantOutputCachePolicy().ServeFromCacheAsync(context, default);

        Assert.True(context.AllowCacheStorage);
    }

    [Theory]
    [InlineData(200, null, true)]
    [InlineData(404, null, false)]
    [InlineData(500, null, false)]
    [InlineData(200, "sp_session=abc", false)]
    public async Task ServeResponse_StoresOnlyCleanSuccesses(int status, string? setCookie, bool stored)
    {
        var context = Context();
        context.AllowCacheStorage = true;
        context.HttpContext.Response.StatusCode = status;
        if (setCookie is not null)
        {
            context.HttpContext.Response.Headers.SetCookie = setCookie;
        }

        await new TenantOutputCachePolicy().ServeResponseAsync(context, default);

        Assert.Equal(stored, context.AllowCacheStorage);
    }
}

public class WorkingHoursCalculatorTests
{
    // 2025-01-06 is a Monday.
    private static DateTime Mon(int hour, int minute = 0) => new(2025, 1, 6, hour, minute, 0, DateTimeKind.Utc);

    [Fact]
    public void EndBeforeStart_IsZero() =>
        Assert.Equal(0, WorkingHoursCalculator.CalculateWorkingHours(Mon(12), Mon(10)));

    [Fact]
    public void SameDay_WithinHours() =>
        Assert.Equal(2.5, WorkingHoursCalculator.CalculateWorkingHours(Mon(10), Mon(12, 30)));

    [Fact]
    public void SameDay_ClampsToWorkingWindow() =>
        Assert.Equal(8.5, WorkingHoursCalculator.CalculateWorkingHours(Mon(6), Mon(22)));

    [Fact]
    public void SameDay_EntirelyOutsideWindow_IsZero()
    {
        Assert.Equal(0, WorkingHoursCalculator.CalculateWorkingHours(Mon(18), Mon(20)));
        Assert.Equal(0, WorkingHoursCalculator.CalculateWorkingHours(Mon(6), Mon(8)));
    }

    [Fact]
    public void SameDay_Weekend_IsZero() =>
        Assert.Equal(0, WorkingHoursCalculator.CalculateWorkingHours(Mon(10).AddDays(-2), Mon(15).AddDays(-2)));

    [Fact]
    public void NonPositiveDailyHours_FallsBackToDefault() =>
        Assert.Equal(8.5, WorkingHoursCalculator.CalculateWorkingHours(Mon(6), Mon(22), 0));

    [Fact]
    public void CustomDailyHours_IsRespected() =>
        Assert.Equal(4, WorkingHoursCalculator.CalculateWorkingHours(Mon(6), Mon(22), 4));

    [Fact]
    public void MultiDay_AcrossWeekend_ExcludesSaturdayAndSunday()
    {
        // Friday 15:00 -> Monday 11:00: 2.5h Friday + 2h Monday.
        var friday = Mon(15).AddDays(4);
        var nextMonday = Mon(11).AddDays(7);

        Assert.Equal(4.5, WorkingHoursCalculator.CalculateWorkingHours(friday, nextMonday));
    }

    [Fact]
    public void MultiDay_CountsFullDaysBetween()
    {
        // Monday 08:00 -> Wednesday 20:00: 8.5 + 8.5 + 8.5.
        Assert.Equal(25.5, WorkingHoursCalculator.CalculateWorkingHours(Mon(8), Mon(20).AddDays(2)));
    }

    [Fact]
    public void MultiDay_StartAfterHoursAndEndBeforeHours_CountsOnlyMiddle()
    {
        // Monday 19:00 -> Wednesday 07:00: only Tuesday.
        Assert.Equal(8.5, WorkingHoursCalculator.CalculateWorkingHours(Mon(19), Mon(7).AddDays(2)));
    }

    [Fact]
    public void MultiDay_StartAndEndOnWeekend_CountsOnlyWeekdays()
    {
        // Saturday -> Sunday a week later: five full weekdays.
        Assert.Equal(42.5, WorkingHoursCalculator.CalculateWorkingHours(Mon(10).AddDays(5), Mon(10).AddDays(13)));
    }

    [Theory]
    [InlineData(DayOfWeek.Monday, true)]
    [InlineData(DayOfWeek.Friday, true)]
    [InlineData(DayOfWeek.Saturday, false)]
    [InlineData(DayOfWeek.Sunday, false)]
    public void IsWorkingDay(DayOfWeek day, bool expected) =>
        Assert.Equal(expected, WorkingHoursCalculator.IsWorkingDay(day));

    [Fact]
    public void CountWorkingDays_TwoWeekSprint_IsTen() =>
        Assert.Equal(10, WorkingHoursCalculator.CountWorkingDays(Mon(0), Mon(0).AddDays(13)));

    [Fact]
    public void CountWorkingDays_InvertedRange_IsZero() =>
        Assert.Equal(0, WorkingHoursCalculator.CountWorkingDays(Mon(0).AddDays(1), Mon(0)));
}
