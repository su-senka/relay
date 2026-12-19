using FluentValidation;
using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Contracts.Queries.CountChildrenOwnedBy;
using Relay.Core.Features.Assignments.Helpers;

namespace Relay.Core.Features.Assignments.Queries.CountChildrenOwnedBy;

/// <summary>
/// After a Solver change: how many direct sub-tasks still name the old Solver as Responsible, and how
/// many of them the caller may change. The new Responsible is the parent's
/// Solver as it now is, which is who the dialog offers.
/// </summary>
public record CountChildrenOwnedByQuery(int ParentId, Guid OwnerGuid) : IRequest<ChildrenOwnedByResponse>;

public sealed class CountChildrenOwnedByQueryValidator : AbstractValidator<CountChildrenOwnedByQuery>
{
    public CountChildrenOwnedByQueryValidator()
    {
        RuleFor(x => x.ParentId).GreaterThan(0);
    }
}

public sealed class CountChildrenOwnedByHandler(IUnitOfWork unitOfWork, ChildOwnerSelector selector)
    : IRequestHandler<CountChildrenOwnedByQuery, ChildrenOwnedByResponse>
{
    public async Task<ChildrenOwnedByResponse> Handle(CountChildrenOwnedByQuery request, CancellationToken cancellationToken)
    {
        var solver = await unitOfWork.AssignmentRepository.GetSolverGuidAsync(request.ParentId);
        if (solver is null || solver == request.OwnerGuid)
        {
            var count = (await unitOfWork.AssignmentRepository.GetChildIdsOwnedByAsync(request.ParentId, request.OwnerGuid)).Count;
            return new ChildrenOwnedByResponse(count, 0);
        }

        var (changeable, skipped) = await selector.SelectAsync(request.ParentId, request.OwnerGuid, solver.Value);
        return new ChildrenOwnedByResponse(changeable.Count + skipped, changeable.Count);
    }
}
