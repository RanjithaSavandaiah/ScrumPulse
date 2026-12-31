namespace ScrumPulse.Infrastructure.Services;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ScrumPulse.Domain.Events;

public interface IDomainEventHandler<in TEvent> where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken = default);
}

public class DomainEventDispatcher(IServiceProvider serviceProvider, ILogger<DomainEventDispatcher> logger)
{
    public async Task DispatchAsync(IDomainEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var eventType = domainEvent.GetType();
        var handlerInterfaceType = typeof(IDomainEventHandler<>).MakeGenericType(eventType);

        var handlers = serviceProvider.GetServices(handlerInterfaceType);
        var handlerList = handlers.ToList();

        logger.LogInformation(
            "Dispatching domain event {EventType} (ID: {EventId}, At: {Timestamp}) to {HandlerCount} handler(s)",
            eventType.Name, domainEvent.EventId, domainEvent.OccurredAtUtc, handlerList.Count);

        foreach (var handler in handlerList)
        {
            try
            {
                var method = handlerInterfaceType.GetMethod("HandleAsync");
                if (method != null)
                {
                    var task = (Task)method.Invoke(handler, [domainEvent, cancellationToken])!;
                    await task;
                }
            }
            catch (Exception exception)
            {
                logger.LogError(exception,
                    "Domain event handler failed for {EventType} (ID: {EventId})",
                    eventType.Name, domainEvent.EventId);
                // The change has already been saved.
            }
        }
    }
}
