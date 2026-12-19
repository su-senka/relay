using Relay.Core.Features.Assignments.Queries.Links;
using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;
using Relay.Core.Features.Assignments.Queries.ListAssignments;

namespace Relay.Core.Features.Assignments.Queries.GetChildrenOf;

public class GetChildrenOfHandler(
    IUnitOfWork unitOfWork,
    IPeopleDirectory directory,
    IAssignmentVisibilityResolver visibility)
    : IRequestHandler<GetChildrenOfQuery, List<ListAssignmentsAssignmentResponse>>
{
    public async Task<List<ListAssignmentsAssignmentResponse>> Handle(GetChildrenOfQuery request, CancellationToken cancellationToken)
    {
        if (request.Ids.Count == 0)
            return [];

        // The open list's department decides who bypasses locks, as it does for the list itself.
        var context = request.DepartmentId is int departmentId
            ? await visibility.ForDepartmentAsync(departmentId, cancellationToken)
            : await visibility.ForCallerAsync(cancellationToken);
        var children = await unitOfWork.AssignmentRepository.GetChildrenOfAsync(request.Ids, request.DepartmentId, context, cancellationToken);
        var mapper = await ListAssignmentRowMapper.ForRowsAsync(directory, children.Select(c => c.Assignment));
        var rows = new List<ListAssignmentsAssignmentResponse>(children.Count);
        foreach (var child in children)
            rows.Add(await mapper.MapAsync(child.Assignment, child.HasChildren));
        await unitOfWork.AssignmentRepository.FillLinkCountsAsync(rows, r => r.Id, (r, n) => r.LinkCount = n, cancellationToken);
        return rows;
    }
}
