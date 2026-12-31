namespace ScrumPulse.Domain.Enums;

/// <summary>Where a work item came from. Imported items are read-only here.</summary>
public enum WorkItemOrigin
{
    Manual = 0,

    AzureDevOps = 1,

    FileImport = 2
}
