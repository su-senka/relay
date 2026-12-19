using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Teams;

/// <summary>A list read that may be narrowed to a team's members.</summary>
public interface ITeamFiltered
{
    int? FilterTeamId { get; }
}

/// <summary>
/// A team filters only for someone who may see the team: otherwise the tasks it returns would
/// say who is in a team of another department. Not found, as the team page answers.
/// </summary>
public sealed class TeamFilterAccessBehavior<TRequest, TResponse>(ITeamAccess access)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is ITeamFiltered { FilterTeamId: { } teamId })
            await access.GetReadableAsync(teamId, cancellationToken);

        return await next(cancellationToken);
    }
}
