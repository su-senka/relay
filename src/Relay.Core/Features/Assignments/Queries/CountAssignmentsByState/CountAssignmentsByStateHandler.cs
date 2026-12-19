using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Models;

namespace Relay.Core.Features.Assignments.Queries.CountAssignmentsByState;

/// <summary>
/// One round trip for all five segment counts. The list used to fire five full list requests (each
/// mapping a row through LDAP) on every filter change to get the same numbers.
/// </summary>
public class CountAssignmentsByStateHandler(IUnitOfWork unitOfWork, IAssignmentVisibilityResolver visibility)
    : IRequestHandler<CountAssignmentsByStateQuery, AssignmentStateCounts>
{
    public async Task<AssignmentStateCounts> Handle(CountAssignmentsByStateQuery request, CancellationToken cancellationToken)
    {
        var filters = AssignmentGridFilters.From(request.Request);
        var context = await visibility.ForDepartmentAsync(filters.DepartmentId, cancellationToken);
        return await unitOfWork.AssignmentRepository.GetStateCountsAsync(filters, context, cancellationToken);
    }
}
