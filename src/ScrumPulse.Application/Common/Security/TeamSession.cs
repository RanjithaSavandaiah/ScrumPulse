namespace ScrumPulse.Application.Common.Security;

using System.Security.Claims;
using ScrumPulse.Domain.Enums;

/// <summary>
/// What a signed-in caller may do. SignInCodeId is null unless the caller used a personal code, which may have
/// been replaced since. MemberId is null unless the caller used an account of the company.
/// </summary>
public readonly record struct TeamSession(Guid TeamId, RoleType Role, string DisplayName, Guid? SignInCodeId = null, Guid? MemberId = null)
{
    private static readonly RoleType[] PrivilegedRoles =
    [
        RoleType.ScrumMaster,
        RoleType.Cdl,
        RoleType.AgileCoach
    ];

    public bool IsPrivileged => Array.IndexOf(PrivilegedRoles, Role) >= 0;

    /// <summary>Whether it is known which member this is.</summary>
    public bool IsPersonal => SignInCodeId is not null || MemberId is not null;

    public IEnumerable<Claim> ToClaims()
    {
        yield return new Claim(ScrumPulseClaimTypes.TeamId, TeamId.ToString());
        yield return new Claim(ScrumPulseClaimTypes.TeamRole, Role.ToString());
        yield return new Claim(ScrumPulseClaimTypes.DisplayName, DisplayName);

        if (SignInCodeId is { } codeId) yield return new Claim(ScrumPulseClaimTypes.SignInCodeId, codeId.ToString());
        if (MemberId is { } memberId) yield return new Claim(ScrumPulseClaimTypes.MemberId, memberId.ToString());
    }

    public ClaimsPrincipal ToPrincipal(string authenticationType) => new(new ClaimsIdentity(ToClaims(), authenticationType));
}
