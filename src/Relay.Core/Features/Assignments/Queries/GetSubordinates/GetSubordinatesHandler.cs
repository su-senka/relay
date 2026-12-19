using Relay.Core.Features.Assignments.Queries.Links;
using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Models;
using Relay.Core.Features.Categories.Models;
using Relay.Core.Features.Sections.Models;
using Relay.Core.Features.Positions.Models;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Departments.Models;
using Relay.Core.Common;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;
using Relay.Core.Features.Assignments.Queries.ListAssignments;
using Department = Relay.Core.Domain.Entities.Department;

namespace Relay.Core.Features.Assignments.Queries.GetSubordinates;

public class GetSubordinatesHandler(
    IUnitOfWork unitOfWork,
    IPeopleDirectory directory,
    IAssignmentVisibilityResolver visibility)
    : IRequestHandler<GetSubordinatesQuery, List<ListAssignmentsAssignmentResponse>>
{
    public async Task<List<ListAssignmentsAssignmentResponse>> Handle(
        GetSubordinatesQuery request,
        CancellationToken cancellationToken)
    {
        var context = await visibility.ForAssignmentAsync(request.Id, cancellationToken);
        var assignments = await unitOfWork.AssignmentRepository.GetSubordinatesWithIncludesAsync(request.Id, context);
        var mapper = await ListAssignmentRowMapper.ForRowsAsync(directory, assignments.Select(i => i.Assignment));
        List<ListAssignmentsAssignmentResponse> rows = [.. await Task.WhenAll(assignments.Select(i => mapper.MapAsync(i.Assignment, i.HasChildren)))];
        await unitOfWork.AssignmentRepository.FillLinkCountsAsync(rows, r => r.Id, (r, n) => r.LinkCount = n, cancellationToken);
        return rows;
    }
}
