namespace ScrumPulse.Tests;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ScrumPulse.Api.Security;
using ScrumPulse.Application.CQRS;
using ScrumPulse.Application.CQRS.WorkItems;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Infrastructure.Registration;
using ScrumPulse.Infrastructure.Services;

/// <summary>The handlers of the application on top of one database.</summary>
internal static class TestMediator
{
    public static IMediator For(IAppDbContext dbContext) =>
        new AppMediator(new ServiceCollection()
            .AddSingleton(dbContext)
            .AddCqrsHandlersFromAssembly(typeof(CreateWorkItemCommand).Assembly)
            .BuildServiceProvider());

    public static ScrumMasterPin Pin(string? pin = null) => new(Options.Create(new ScrumMasterOptions { Pin = pin }));
}
