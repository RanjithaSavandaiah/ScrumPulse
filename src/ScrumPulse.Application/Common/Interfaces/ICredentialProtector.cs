namespace ScrumPulse.Application.Common.Interfaces;

/// <summary>Encrypts the access tokens of board connections.</summary>
public interface ICredentialProtector
{
    string Protect(string plainTextCredential);

    /// <summary>Null when the token cannot be decrypted, for example after the signing key was changed.</summary>
    string? Unprotect(string encryptedCredential);
}
