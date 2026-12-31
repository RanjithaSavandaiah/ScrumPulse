namespace ScrumPulse.Infrastructure.Services;

using System.Collections.Concurrent;
using System.Linq.Expressions;
using Microsoft.Extensions.DependencyInjection;
using ScrumPulse.Application.CQRS;

/// <summary>Finds and calls the handler of a command or query.</summary>
public sealed class AppMediator(IServiceProvider serviceProvider) : IMediator
{
    private static readonly ConcurrentDictionary<(Type, Type), Func<object, object, CancellationToken, Task<object>>>
        _handlerDelegateCache = new();

    public async Task<TResponse> SendAsync<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default)
    {
        var result = await DispatchAsync(command, typeof(ICommandHandler<,>), typeof(TResponse), cancellationToken);
        return (TResponse)result;
    }

    public async Task<TResponse> QueryAsync<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default)
    {
        var result = await DispatchAsync(query, typeof(IQueryHandler<,>), typeof(TResponse), cancellationToken);
        return (TResponse)result;
    }

    private async Task<object> DispatchAsync(object request, Type openHandlerType, Type responseType, CancellationToken cancellationToken)
    {
        var requestType = request.GetType();
        var handlerType = openHandlerType.MakeGenericType(requestType, responseType);
        var handler = serviceProvider.GetRequiredService(handlerType);

        var invoker = _handlerDelegateCache.GetOrAdd((requestType, responseType), _ =>
        {
            return CompileHandlerDelegate(handlerType, requestType, responseType);
        });

        return await invoker(handler, request, cancellationToken);
    }

    /// <summary>Compiled once per handler type, so later calls need no reflection.</summary>
    private static Func<object, object, CancellationToken, Task<object>> CompileHandlerDelegate(
        Type handlerType, Type requestType, Type responseType)
    {
        var method = handlerType.GetMethod("HandleAsync")!;

        var handlerParam = Expression.Parameter(typeof(object), "handler");
        var requestParam = Expression.Parameter(typeof(object), "request");
        var cancellationTokenParameter = Expression.Parameter(typeof(CancellationToken), "cancellationToken");

        var handlerCast = Expression.Convert(handlerParam, handlerType);
        var requestCast = Expression.Convert(requestParam, requestType);

        var call = Expression.Call(handlerCast, method, requestCast, cancellationTokenParameter);

        var boxed = Expression.Call(typeof(AppMediator), nameof(BoxAsync), [responseType], call);

        var lambda = Expression.Lambda<Func<object, object, CancellationToken, Task<object>>>(
            boxed, handlerParam, requestParam, cancellationTokenParameter);

        return lambda.Compile();
    }

    // Task.Result would wrap the exception of the handler.
    private static async Task<object> BoxAsync<TResponse>(Task<TResponse> task) => (await task)!;
}
