using Relay.Core.Common.Messaging;

namespace Relay.Core.Common.Behaviors;

public class AuthorizationBehavior<TRequest, TResponse>(IEnumerable<IAuthorizer<TRequest>> authorizers)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        foreach (var authorizer in authorizers)
        {
            var result = await authorizer.AuthorizeAsync(request, cancellationToken);

            if (!result.IsAuthorized)
                throw new UnauthorizedAccessException(
                    result.FailureReason ?? "You are not authorized to perform this action.");
        }

        return await next();
    }
}
