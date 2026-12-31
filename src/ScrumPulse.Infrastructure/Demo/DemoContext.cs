namespace ScrumPulse.Infrastructure.Demo;

using ScrumPulse.Application.Common.Interfaces;

/// <summary>The demo of the current request, if it is one. Set before anything asks for the database.</summary>
public sealed class DemoContext : IDemoContext
{
    public DemoSandbox? Sandbox { get; set; }

    public bool IsActive => Sandbox is not null;
}
