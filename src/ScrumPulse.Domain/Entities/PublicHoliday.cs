namespace ScrumPulse.Domain.Entities;

using ScrumPulse.Domain.Common;

/// <summary>A day off for the whole squad, or for everybody who works at one location.</summary>
public class PublicHoliday : BaseEntity
{
    public DateOnly Date { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>Empty for everybody. Otherwise the same text as at the member.</summary>
    public string Location { get; set; } = string.Empty;

    public bool AppliesTo(string location) =>
        Location.Length == 0 || Location.Equals(location.Trim(), StringComparison.OrdinalIgnoreCase);
}
