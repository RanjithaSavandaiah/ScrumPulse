namespace ScrumPulse.Infrastructure.Security;

using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using ScrumPulse.Application.Common.Interfaces;

/// <summary>
/// Encrypts board tokens with AES-256-GCM. The key is derived from the session signing key, so changing that
/// means connecting the boards again.
/// </summary>
public sealed class CredentialProtector(SessionSigningKey signingKey, ILogger<CredentialProtector> logger) : ICredentialProtector
{
    // Changing this makes all stored tokens unreadable.
    private const string Purpose = "ScrumPulse.BoardConnection.AccessToken.v2";

    private static readonly int NonceSize = AesGcm.NonceByteSizes.MaxSize;
    private static readonly int TagSize = AesGcm.TagByteSizes.MaxSize;

    private readonly byte[] _key = HKDF.DeriveKey(HashAlgorithmName.SHA256, signingKey.Key.Key, 32, info: Encoding.UTF8.GetBytes(Purpose));

    /// <inheritdoc />
    public string Protect(string plainTextCredential)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plainTextCredential);

        var plain = Encoding.UTF8.GetBytes(plainTextCredential);
        var payload = new byte[NonceSize + TagSize + plain.Length];
        var nonce = payload.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);

        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plain, payload.AsSpan(NonceSize + TagSize), payload.AsSpan(NonceSize, TagSize));

        return Convert.ToBase64String(payload);
    }

    /// <inheritdoc />
    public string? Unprotect(string encryptedCredential)
    {
        if (string.IsNullOrWhiteSpace(encryptedCredential))
        {
            return null;
        }

        try
        {
            var payload = Convert.FromBase64String(encryptedCredential);
            var plain = new byte[payload.Length - NonceSize - TagSize];

            using var aes = new AesGcm(_key, TagSize);
            aes.Decrypt(payload.AsSpan(0, NonceSize), payload.AsSpan(NonceSize + TagSize), payload.AsSpan(NonceSize, TagSize), plain);

            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception exception) when (exception is FormatException or OverflowException or CryptographicException)
        {
            // Without the message, it can contain part of the token.
            logger.LogWarning(
                "A stored board credential could not be decrypted ({ExceptionType}). The squad will need to reconnect its board.",
                exception.GetType().Name);

            return null;
        }
    }
}
