namespace ScrumPulse.Application.Common.Interfaces;

/// <summary>Squad and user of the current request.</summary>
public interface ITenantContext
{
    /// <summary>Null for work outside a request.</summary>
    Guid? CurrentTeamId { get; set; }

    string? CurrentUser { get; set; }
}
