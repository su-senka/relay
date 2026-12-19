namespace Relay.Core.Common.Behaviors;

public interface IAuthorizer<in TRequest>
{
    Task<AuthorizationResult> AuthorizeAsync(TRequest request, CancellationToken cancellationToken);
}
