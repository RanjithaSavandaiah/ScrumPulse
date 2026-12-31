namespace ScrumPulse.Infrastructure.Registration;

using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using ScrumPulse.Application.CQRS;

/// <summary>Registers all command and query handlers of an assembly.</summary>
public static class CqrsHandlerScanner
{
    public static IServiceCollection AddCqrsHandlersFromAssembly(
        this IServiceCollection services, Assembly assembly)
    {
        var handlerInterfaceTypes = new[]
        {
            typeof(ICommandHandler<,>),
            typeof(IQueryHandler<,>)
        };

        var concreteHandlers = assembly.GetTypes()
            .Where(type => type is { IsAbstract: false, IsInterface: false })
            .SelectMany(type => type.GetInterfaces()
                .Where(iface => iface.IsGenericType &&
                                handlerInterfaceTypes.Contains(iface.GetGenericTypeDefinition()))
                .Select(iface => new { Interface = iface, Implementation = type }));

        foreach (var handler in concreteHandlers)
        {
            services.AddScoped(handler.Interface, handler.Implementation);
        }

        return services;
    }
}
