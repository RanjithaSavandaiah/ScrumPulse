namespace ScrumPulse.Domain.Entities;

using ScrumPulse.Domain.Common;

/// <summary>
/// Proves which member a session belongs to. Only the hash is stored. Not part of TeamMember, because members
/// are returned by the roster and the export.
/// </summary>
public class MemberSignInCode : BaseEntity
{
    public Guid TeamMemberId { get; set; }

    public string CodeHash { get; set; } = string.Empty;
}
