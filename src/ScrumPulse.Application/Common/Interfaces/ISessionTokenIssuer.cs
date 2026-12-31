namespace ScrumPulse.Application.Common.Interfaces;

using ScrumPulse.Application.Common.Security;

/// <summary>Issues the signed tokens that carry team and role.</summary>
public interface ISessionTokenIssuer
{
    string IssueToken(TeamSession session, TimeSpan lifetime);
}
