namespace ScrumPulse.Application.Common.Interfaces;

/// <summary>Whether the current request belongs to a demo. A demo never reaches the database, AI or Azure DevOps.</summary>
public interface IDemoContext
{
    bool IsActive { get; }
}
