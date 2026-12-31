namespace ScrumPulse.Domain.Entities;

using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Enums;

/// <summary>One per squad. Nothing is ever written to the board.</summary>
public class BoardConnection : BaseEntity
{
    public WorkItemOrigin Provider { get; set; } = WorkItemOrigin.AzureDevOps;

    /// <summary>For example https://dev.azure.com/contoso.</summary>
    public string OrganizationUrl { get; set; } = string.Empty;

    public string ProjectName { get; set; } = string.Empty;

    public string? TeamOrAreaPath { get; set; }

    // Encrypted, and never returned by an endpoint.
    public string? EncryptedCredential { get; set; }

    public string? StateMappingJson { get; set; }

    public DateTime? LastSyncedAtUtc { get; set; }

    public string? LastSyncStatus { get; set; }

    public int LastSyncItemCount { get; set; }

    public BoardAssigneeFilter AssigneeFilter { get; set; } = BoardAssigneeFilter.RosterMembersOnly;

    public ContentSensitivityPolicy ContentPolicy { get; set; } = ContentSensitivityPolicy.MetricsOnly;

    public bool IsEnabled { get; set; } = true;

    public bool HasStoredCredential => !string.IsNullOrWhiteSpace(EncryptedCredential);
}
