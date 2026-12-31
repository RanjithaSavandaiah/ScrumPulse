namespace ScrumPulse.Application.Common.Security;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Domain.Entities;

public static class SignedInMemberExtensions
{
    /// <summary>
    /// The signed-in member, or null when the session is not personal, the code was replaced or the member left.
    /// Always reads the database, so a new code works at once.
    /// </summary>
    public static async Task<TeamMember?> FindSignedInMemberAsync(
        this IAppDbContext dbContext,
        TeamSession session,
        CancellationToken cancellationToken = default)
    {
        if (session.MemberId is { } memberId)
        {
            return await dbContext.TeamMembers
                .AsNoTracking()
                .FirstOrDefaultAsync(member => member.Id == memberId && member.IsActive && member.TeamId == session.TeamId, cancellationToken);
        }

        if (session.SignInCodeId is not { } codeId)
        {
            return null;
        }

        return await dbContext.MemberSignInCodes
            .AsNoTracking()
            .Where(code => code.Id == codeId && code.TeamId == session.TeamId)
            .Join(
                dbContext.TeamMembers.Where(member => member.IsActive && member.TeamId == session.TeamId),
                code => code.TeamMemberId,
                member => member.Id,
                (_, member) => member)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
