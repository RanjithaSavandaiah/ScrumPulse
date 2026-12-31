namespace ScrumPulse.Application.Integration;

using ScrumPulse.Domain.Entities;

/// <summary>Finds the squad member behind a name on the board.</summary>
internal static class RosterLookup
{
    /// <summary>
    /// An exported file can hold the whole project, so items of people outside the squad are dropped. Unassigned
    /// items stay.
    /// </summary>
    public static IReadOnlyList<ImportedWorkItem> KeepRosterItems(
        IReadOnlyList<ImportedWorkItem> items,
        IReadOnlyList<TeamMember> rosterMembers,
        out int excludedCount)
    {
        var rosterNames = Build(rosterMembers);

        var kept = items
            .Where(item =>
                string.IsNullOrWhiteSpace(item.AssignedToDisplayName) ||
                rosterNames.ContainsKey(item.AssignedToDisplayName.Trim()))
            .ToList();

        excludedCount = items.Count - kept.Count;

        return kept;
    }

    /// <summary>By name, email and the part before the @, because boards and rosters rarely use the same one.</summary>
    public static Dictionary<string, Guid> Build(IReadOnlyList<TeamMember> rosterMembers)
    {
        var lookup = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);

        foreach (var member in rosterMembers)
        {
            if (!string.IsNullOrWhiteSpace(member.Name))
            {
                lookup.TryAdd(member.Name.Trim(), member.Id);
            }

            if (string.IsNullOrWhiteSpace(member.Email))
            {
                continue;
            }

            lookup.TryAdd(member.Email.Trim(), member.Id);

            var localPart = member.Email.Split('@')[0].Replace('.', ' ').Trim();

            if (localPart.Length > 0)
            {
                lookup.TryAdd(localPart, member.Id);
            }
        }

        return lookup;
    }
}
