namespace Relay.Core.Common.Messaging;

// Marker for every request; startup checks use it to find commands that lack an authorizer.
public interface IBaseRequest;

public interface IRequest<out TResponse> : IBaseRequest;

// A request with no result. Its handlers implement IRequestHandler<TRequest>.
public interface IRequest : IRequest<Nothing>;

public readonly record struct Nothing
{
    public static readonly Nothing Value = default;
}

public interface IRequestHandler<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken);
}

public interface IRequestHandler<in TRequest>
    where TRequest : IRequest
{
    Task Handle(TRequest request, CancellationToken cancellationToken);
}

public delegate Task<TResponse> RequestHandlerDelegate<TResponse>(CancellationToken cancellationToken = default);

// Wraps a handler; behaviours run in registration order, the first registered outermost.
public interface IPipelineBehavior<in TRequest, TResponse>
    where TRequest : notnull
{
    Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken);
}

public interface IMediator
{
    Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);
}
