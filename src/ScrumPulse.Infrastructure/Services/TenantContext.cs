namespace ScrumPulse.Infrastructure.Services;

using ScrumPulse.Application.Common.Interfaces;

public class TenantContext : ITenantContext
{
    public Guid? CurrentTeamId { get; set; }
    public string? CurrentUser { get; set; }
}
