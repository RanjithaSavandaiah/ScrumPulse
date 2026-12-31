namespace ScrumPulse.Tests.Api;

using System.Text.Json;
using ScrumPulse.Api;
using Xunit;

public class UtcDateTimeConverterTests
{
    private static readonly JsonSerializerOptions Options = new() { Converters = { new UtcDateTimeConverter() } };

    [Theory]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Utc)]
    public void Date_IsSentAsUtc(DateTimeKind kind)
    {
        DateTime? date = new DateTime(2026, 3, 2, 0, 0, 0, kind);

        Assert.Equal("\"2026-03-02T00:00:00Z\"", JsonSerializer.Serialize(date, Options));
    }

    [Fact]
    public void LocalTime_IsConvertedAndReadBackAsTheSameMoment()
    {
        var local = new DateTime(2026, 3, 2, 9, 30, 0, DateTimeKind.Local);

        var json = JsonSerializer.Serialize(local, Options);

        Assert.EndsWith("Z\"", json);
        Assert.Equal(local.ToUniversalTime(), JsonSerializer.Deserialize<DateTime>(json, Options).ToUniversalTime());
    }
}