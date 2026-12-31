namespace ScrumPulse.Application.Common.Security;

using System.Security.Cryptography;
using System.Text;

/// <summary>Creates and hashes the personal codes squad members sign in with.</summary>
public static class SignInCode
{
    // No 0/O, 1/I/L or U, so a code can be read aloud or copied by hand.
    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const int GroupCount = 4;
    private const int GroupLength = 4;

    /// <summary>Returns a new random code, such as <c>7KQM-2XHD-9RTW-B4NZ</c>.</summary>
    public static string Generate() =>
        string.Join('-', Enumerable.Range(0, GroupCount)
            .Select(_ => RandomNumberGenerator.GetString(Alphabet, GroupLength)));

    /// <summary>
    /// Hashes a code, ignoring case, spaces and dashes. SHA-256 is enough because codes are random, unlike
    /// passwords.
    /// </summary>
    public static string Hash(string code)
    {
        var normalized = string.Concat(code.Where(char.IsLetterOrDigit)).ToUpperInvariant();
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
    }
}
