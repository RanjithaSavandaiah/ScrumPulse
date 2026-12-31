namespace ScrumPulse.Domain.Common;

using System.Security.Cryptography;
using System.Text;

public static class TitleFingerprint
{
    /// <summary>The same for the same title under the same parent, ignoring case and spaces.</summary>
    public static string Of(string? parentKey, string title)
    {
        var words = title.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{parentKey}|{string.Join(' ', words)}"));

        return Convert.ToHexString(hash.AsSpan(0, 16));
    }
}
