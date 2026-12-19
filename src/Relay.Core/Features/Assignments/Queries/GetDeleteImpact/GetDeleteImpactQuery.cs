using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Assignments.Queries.GetDeleteImpact;

/// <summary>What a delete of these tasks takes along, for the confirm dialog.</summary>
public record GetDeleteImpactQuery(IReadOnlyCollection<int> Ids) : IRequest<GetDeleteImpactResponse>;

/// <param name="SubTaskCount">Live sub-tasks that go with the selection, not counting the selected tasks themselves.</param>
public record GetDeleteImpactResponse(int SubTaskCount);

/// <summary>The body of <c>POST assignments/delete-impact</c>.</summary>
public sealed class GetDeleteImpactRequest
{
    public List<int>? Ids { get; set; }
}
