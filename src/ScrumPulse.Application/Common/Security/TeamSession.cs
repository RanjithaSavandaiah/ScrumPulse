namespace ScrumPulse.Application.Common.Security;

using ScrumPulse.Domain.Enums;

/// <summary>
/// What a signed-in caller may do. SignInCodeId is null unless the caller used a personal code, which may have
/// been replaced since.
/// </summary>
public readonly record struct TeamSession(Guid TeamId, RoleType Role, string DisplayName, Guid? SignInCodeId = null)
{
    private static readonly RoleType[] PrivilegedRoles =
    [
        RoleType.ScrumMaster,
        RoleType.Cdl,
        RoleType.AgileCoach
    ];

    public bool IsPrivileged => Array.IndexOf(PrivilegedRoles, Role) >= 0;
}
