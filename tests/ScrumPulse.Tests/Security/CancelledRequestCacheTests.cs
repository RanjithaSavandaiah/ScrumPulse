namespace ScrumPulse.Tests.Security;

using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ScrumPulse.Api.Middleware;
using ScrumPulse.Api.Security;
using ScrumPulse.Domain.Enums;
using System.Security.Claims;
using ScrumPulse.Application.Common.Security;
using Xunit;

public class CancelledRequestCacheTests
{
    [Fact]
    public async Task IdenticalRequest_IsAnsweredWhenTheFirstOneWasCancelled()
    {
        var firstHasStarted = new TaskCompletionSource();
        var secondIsWaiting = new TaskCompletionSource();
        using var leaving = new CancellationTokenSource();
        var (arrived, calls) = (0, 0);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddOutputCache(options => options.AddBasePolicy(policy => policy.AddPolicy<TenantOutputCachePolicy>(), excludeDefaultPolicy: true));
        await using var app = builder.Build();
        app.Use((context, next) =>
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ScrumPulseClaimTypes.TeamId, "11111111-1111-1111-1111-111111111111"),
                    new Claim(ScrumPulseClaimTypes.TeamRole, nameof(RoleType.Developer)),
                    new Claim(ScrumPulseClaimTypes.DisplayName, "Anna")
                ],
                "Test"));
            return next(context);
        });
        // The same order as in the app: a cancelled request leaves the cache as an exception.
        app.UseMiddleware<GlobalExceptionHandlerMiddleware>();
        app.Use(async (context, next) =>
        {
            var isSecond = Interlocked.Increment(ref arrived) == 2;
            var answer = next(context);
            if (isSecond) secondIsWaiting.SetResult();
            await answer;
        });
        app.UseOutputCache();
        app.MapGet("/api/pullrequests", async (HttpContext context) =>
        {
            if (Interlocked.Increment(ref calls) > 1) return Results.Ok("pull requests");

            firstHasStarted.SetResult();
            await secondIsWaiting.Task;
            await leaving.CancelAsync();
            await Task.Delay(Timeout.Infinite, context.RequestAborted);
            return Results.Ok();
        });
        await app.StartAsync();
        using var client = app.GetTestClient();

        var first = client.GetAsync("/api/pullrequests", leaving.Token);
        await firstHasStarted.Task;
        var second = client.GetAsync("/api/pullrequests");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        Assert.Equal(HttpStatusCode.OK, (await second.WaitAsync(TimeSpan.FromSeconds(10))).StatusCode);
    }
}
