namespace ScrumPulse.Api.Security;

using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

public sealed class ScrumMasterOptions
{
    public string? Pin { get; set; }
}

/// <summary>The PIN that raises a session to Scrum Master.</summary>
public sealed class ScrumMasterPin(IOptions<ScrumMasterOptions> options)
{
    private readonly string? _pin = options.Value.Pin?.Trim();

    public bool IsConfigured => !string.IsNullOrEmpty(_pin);

    /// <summary>Constant time, so the duration does not give away how many digits are right.</summary>
    public bool Matches(string? supplied) =>
        IsConfigured && CryptographicOperations.FixedTimeEquals(Hash(supplied?.Trim() ?? string.Empty), Hash(_pin!));

    private static byte[] Hash(string text) => SHA256.HashData(Encoding.UTF8.GetBytes(text));
}
