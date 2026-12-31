namespace ScrumPulse.Infrastructure.Security;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.Common.Security;

public sealed class JwtSessionTokenIssuer(SessionSigningKey signingKey) : ISessionTokenIssuer
{
    public const string Issuer = "scrumpulse";
    public const string Audience = "scrumpulse-app";

    private readonly SigningCredentials _signingCredentials = new(signingKey.Key, SecurityAlgorithms.HmacSha256);
    private readonly JwtSecurityTokenHandler _tokenHandler = new();

    /// <inheritdoc />
    public string IssueToken(TeamSession session, TimeSpan lifetime)
    {
        List<Claim> claims = [.. session.ToClaims(), new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())];

        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.Add(lifetime),
            signingCredentials: _signingCredentials);

        return _tokenHandler.WriteToken(token);
    }
}
