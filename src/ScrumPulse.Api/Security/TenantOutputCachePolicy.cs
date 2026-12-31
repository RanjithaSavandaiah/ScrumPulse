namespace ScrumPulse.Api.Security;

using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.Primitives;
using ScrumPulse.Application.Common.Security;

/// <summary>
/// Caches per squad and privilege. The cache runs before the role filters, so without the privilege a developer
/// could get a Scrum Master's response. Anonymous requests are not cached.
/// </summary>
public sealed class TenantOutputCachePolicy(TimeSpan duration) : IOutputCachePolicy
{
    private static readonly TimeSpan DefaultDuration = TimeSpan.FromSeconds(15);

    /// <summary>Responses that differ between members of one squad, or that must reflect a change at once.</summary>
    private static readonly PathString[] UncachedPaths = ["/api/teams", "/api/auth", "/api/my"];

    /// <summary>For <c>AddPolicy&lt;T&gt;()</c>, which needs a constructor without parameters.</summary>
    public TenantOutputCachePolicy() : this(DefaultDuration)
    {
    }

    public static string TagFor(Guid teamId) => $"squad:{teamId}";

    public ValueTask CacheRequestAsync(OutputCacheContext context, CancellationToken cancellationToken)
    {
        var session = context.HttpContext.User.GetTeamSession();

        var path = context.HttpContext.Request.Path;

        if (session is null || UncachedPaths.Any(uncached => path.StartsWithSegments(uncached)))
        {
            context.EnableOutputCaching = false;
            return ValueTask.CompletedTask;
        }

        context.EnableOutputCaching = true;
        context.ResponseExpirationTimeSpan = duration;

        context.AllowCacheLookup = HttpMethods.IsGet(context.HttpContext.Request.Method)
            || HttpMethods.IsHead(context.HttpContext.Request.Method);
        context.AllowCacheStorage = context.AllowCacheLookup;
        // With locking, identical requests wait for the first one and fail with it when that one is cancelled.
        context.AllowLocking = false;

        context.CacheVaryByRules.CacheKeyPrefix = 
            $"team:{session.Value.TeamId}:privileged:{session.Value.IsPrivileged}";

        context.Tags.Add(TagFor(session.Value.TeamId));

        // The query string is not in the key by default.
        context.CacheVaryByRules.QueryKeys = "*";

        return ValueTask.CompletedTask;
    }

    public ValueTask ServeFromCacheAsync(OutputCacheContext context, CancellationToken cancellationToken)
        => ValueTask.CompletedTask;

    public ValueTask ServeResponseAsync(OutputCacheContext context, CancellationToken cancellationToken)
    {
        // A cached Set-Cookie would hand somebody else's session out.
        if (!StringValues.IsNullOrEmpty(context.HttpContext.Response.Headers.SetCookie))
        {
            context.AllowCacheStorage = false;
            return ValueTask.CompletedTask;
        }

        if (context.HttpContext.Response.StatusCode != StatusCodes.Status200OK)
        {
            context.AllowCacheStorage = false;
        }

        return ValueTask.CompletedTask;
    }
}
