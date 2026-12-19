using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;

namespace Relay.Core.Common.Messaging;

internal sealed class Mediator(IServiceProvider services) : IMediator
{
    private static readonly ConcurrentDictionary<Type, object> Pipelines = new();

    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var pipeline = (RequestPipeline<TResponse>)Pipelines.GetOrAdd(
            request.GetType(),
            static type => Activator.CreateInstance(
                typeof(RequestPipeline<,>).MakeGenericType(type, typeof(TResponse)))!);

        return pipeline.Handle(request, services, cancellationToken);
    }
}

internal abstract class RequestPipeline<TResponse>
{
    public abstract Task<TResponse> Handle(IRequest<TResponse> request, IServiceProvider services, CancellationToken cancellationToken);
}

internal sealed class RequestPipeline<TRequest, TResponse> : RequestPipeline<TResponse>
    where TRequest : IRequest<TResponse>
{
    public override Task<TResponse> Handle(IRequest<TResponse> request, IServiceProvider services, CancellationToken cancellationToken)
    {
        var typed = (TRequest)request;
        var handler = services.GetRequiredService<IRequestHandler<TRequest, TResponse>>();

        RequestHandlerDelegate<TResponse> next = ct => handler.Handle(typed, Pick(ct, cancellationToken));

        foreach (var behavior in services.GetServices<IPipelineBehavior<TRequest, TResponse>>().Reverse())
        {
            var inner = next;
            next = ct => behavior.Handle(typed, inner, Pick(ct, cancellationToken));
        }

        return next(cancellationToken);
    }

    private static CancellationToken Pick(CancellationToken passed, CancellationToken original)
        => passed.CanBeCanceled ? passed : original;
}

// Lets a void handler serve the IRequestHandler<TRequest, Nothing> the pipeline resolves.
internal sealed class VoidRequestHandler<TRequest>(IRequestHandler<TRequest> inner) : IRequestHandler<TRequest, Nothing>
    where TRequest : IRequest
{
    public async Task<Nothing> Handle(TRequest request, CancellationToken cancellationToken)
    {
        await inner.Handle(request, cancellationToken);
        return Nothing.Value;
    }
}
