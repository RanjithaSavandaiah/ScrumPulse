namespace ScrumPulse.Application.Common.Security;

using System.Security.Claims;
using ScrumPulse.Domain.Enums;

public static class ClaimsPrincipalExtensions
{
    extension(ClaimsPrincipal? principal)
    {
        /// <summary>The team session, or null when the caller is not signed in.</summary>
        public TeamSession? GetTeamSession()
        {
            if (principal?.Identity?.IsAuthenticated != true)
            {
                return null;
            }

            var teamIdClaim = principal.FindFirst(ScrumPulseClaimTypes.TeamId)?.Value;
            if (!Guid.TryParse(teamIdClaim, out var teamId) || teamId == Guid.Empty)
            {
                return null;
            }

            // Unknown roles become Developer, so renaming a role does not lock anybody out.
            var roleClaim = principal.FindFirst(ScrumPulseClaimTypes.TeamRole)?.Value;
            var role = Enum.TryParse<RoleType>(roleClaim, ignoreCase: true, out var parsedRole)
                ? parsedRole
                : RoleType.Developer;

            var displayName = principal.FindFirst(ScrumPulseClaimTypes.DisplayName)?.Value;

            return new TeamSession(
                teamId,
                role,
                string.IsNullOrWhiteSpace(displayName) ? "Member" : displayName,
                Guid.TryParse(principal.FindFirst(ScrumPulseClaimTypes.SignInCodeId)?.Value, out var codeId) ? codeId : null,
                Guid.TryParse(principal.FindFirst(ScrumPulseClaimTypes.MemberId)?.Value, out var memberId) ? memberId : null);
        }

        /// <summary>
        /// Adds the squad and the kind of record to a request key. Otherwise the key of another squad would return its
        /// data.
        /// </summary>
        public string? OwnRequestKey(string kind, string? key) =>
            string.IsNullOrWhiteSpace(key) ? null : $"request:{principal.GetTeamSession()?.TeamId}:{kind}:{key}";
    }
}
