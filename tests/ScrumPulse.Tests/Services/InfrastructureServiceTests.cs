namespace ScrumPulse.Tests.Services;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.Infrastructure.Security;
using ScrumPulse.Infrastructure.Services;
using Xunit;

public class MemoryIdempotencyStoreBehaviourTests
{
    [Fact]
    public async Task Exists_IsTrueForLiveEntry_AndFalseForMissing()
    {
        using var store = new MemoryIdempotencyStore();
        await store.SaveResponseAsync("k", 1);

        Assert.True(await store.ExistsAsync("k"));
        Assert.False(await store.ExistsAsync("missing"));
    }

    [Fact]
    public async Task ExpiredEntry_IsRemovedOnExistsAndGet()
    {
        using var store = new MemoryIdempotencyStore();
        await store.SaveResponseAsync("a", 1, TimeSpan.FromMilliseconds(-1));
        await store.SaveResponseAsync("b", 2, TimeSpan.FromMilliseconds(-1));

        Assert.False(await store.ExistsAsync("a"));
        Assert.Equal(0, await store.GetResponseAsync<int>("b"));
        Assert.Equal(0, store.Count);
    }

    [Fact]
    public async Task Get_RoundTripsTypedValue()
    {
        using var store = new MemoryIdempotencyStore();
        await store.SaveResponseAsync("k", new Payload("fika", 5));

        var value = await store.GetResponseAsync<Payload>("k");

        Assert.Equal(new Payload("fika", 5), value);
    }

    [Fact]
    public async Task AtCapacity_ExpiredEntriesAreEvictedFirst()
    {
        using var store = new MemoryIdempotencyStore();
        for (var index = 0; index < 10_000; index++)
        {
            await store.SaveResponseAsync($"old-{index}", index, TimeSpan.FromMilliseconds(-1));
        }

        await store.SaveResponseAsync("fresh", 1);

        Assert.Equal(1, store.Count);
        Assert.True(await store.ExistsAsync("fresh"));
    }

    [Fact]
    public async Task AtCapacity_WithNothingExpired_OldestEntryIsDropped()
    {
        using var store = new MemoryIdempotencyStore();
        await store.SaveResponseAsync("oldest", 0, TimeSpan.FromMinutes(1));
        for (var index = 1; index < 10_000; index++)
        {
            await store.SaveResponseAsync($"k-{index}", index, TimeSpan.FromHours(2));
        }

        await store.SaveResponseAsync("newest", 1);

        Assert.Equal(10_000, store.Count);
        Assert.False(await store.ExistsAsync("oldest"));
        Assert.True(await store.ExistsAsync("newest"));
    }

    [Fact]
    public async Task Dispose_ClearsEntries()
    {
        var store = new MemoryIdempotencyStore();
        await store.SaveResponseAsync("k", 1);

        store.Dispose();

        Assert.Equal(0, store.Count);
    }

    [Fact]
    public async Task CleanupService_StartsAndStops()
    {
        using var store = new MemoryIdempotencyStore();
        using var service = new IdempotencyCleanupService(store, NullLogger<IdempotencyCleanupService>.Instance);

        await service.StartAsync(CancellationToken.None);
        await service.StopAsync(CancellationToken.None);

        // Stopping before the loop is scheduled cancels it instead of completing it, and both are clean.
        Assert.True(service.ExecuteTask!.IsCompleted);
        Assert.False(service.ExecuteTask.IsFaulted);
    }

    private sealed record Payload(string Name, int Value);
}

public class CredentialProtectorTests
{
    private static CredentialProtector Create(string signingKey = "one-signing-key-of-at-least-32-characters") =>
        new(SessionSigningKey.Resolve(
            new ConfigurationBuilder().AddInMemoryCollection([new("Auth:SessionSigningKey", signingKey)]).Build(), isDevelopment: false),
            NullLogger<CredentialProtector>.Instance);

    [Fact]
    public void Credential_CanStillBeReadAfterARestartAndByAnotherInstance()
    {
        Assert.Equal("my-pat", Create().Unprotect(Create().Protect("my-pat")));
    }

    [Fact]
    public void SameCredential_LooksDifferentEachTimeItIsStored()
    {
        Assert.NotEqual(Create().Protect("my-pat"), Create().Protect("my-pat"));
    }

    [Fact]
    public void ChangedPayload_IsRejected()
    {
        var payload = Convert.FromBase64String(Create().Protect("my-pat"));
        payload[^1] ^= 1;

        Assert.Null(Create().Unprotect(Convert.ToBase64String(payload)));
    }

    [Fact]
    public void Protect_ThenUnprotect_RoundTrips()
    {
        var protector = Create();

        var cipher = protector.Protect("my-pat");

        Assert.NotEqual("my-pat", cipher);
        Assert.Equal("my-pat", protector.Unprotect(cipher));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Protect_RejectsBlank(string value)
    {
        Assert.ThrowsAny<ArgumentException>(() => Create().Protect(value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Unprotect_Blank_ReturnsNull(string value)
    {
        Assert.Null(Create().Unprotect(value));
    }

    [Fact]
    public void Unprotect_ForeignOrCorruptPayload_ReturnsNull()
    {
        var cipher = Create().Protect("my-pat");

        Assert.Null(Create("another-signing-key-of-at-least-32-characters").Unprotect(cipher));
        Assert.Null(Create().Unprotect("not-a-protected-payload"));
        Assert.Null(Create().Unprotect("AAAA"));
    }
}
