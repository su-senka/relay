using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Contracts.Queries.GetLockImpact;

namespace Relay.Core.Features.Assignments.Queries.GetLockImpact;

/// <summary>
/// Answers "N users will lose visibility" for the confirm dialog, and doubles as the
/// authoring-time "who can see this?" affordance.
/// </summary>
public class GetLockImpactHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<GetLockImpactQuery, GetLockImpactResponse>
{
    public async Task<GetLockImpactResponse> Handle(
        GetLockImpactQuery request,
        CancellationToken cancellationToken)
    {
        var assignment = await unitOfWork.AssignmentRepository.GetByIdAsync(request.Id);
        var subtree = (await unitOfWork.AssignmentRepository.GetFullHierarchyList(assignment)).ToList();

        var losing = await unitOfWork.AssignmentRepository.CountViewersLosingVisibilityAsync(
            assignment.HierarchyPath, cancellationToken);
        var retained = await unitOfWork.AssignmentRepository.GetLockRetainedViewersAsync(
            assignment.HierarchyPath, cancellationToken);

        return new GetLockImpactResponse
        {
            AssignmentId = assignment.Id,
            IsLocked = assignment.IsLocked,
            ViewersLosingVisibility = losing,
            ViewersRetainingVisibility = retained.Count,
            AssignmentsInSubtree = subtree.Count,
        };
    }
}
