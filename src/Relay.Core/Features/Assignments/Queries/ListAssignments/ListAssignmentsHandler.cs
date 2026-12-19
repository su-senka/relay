using Relay.Core.Features.Assignments.Queries.Links;
using Relay.Core.Common.Messaging;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Models;
using Relay.Core.Features.Categories.Models;
using Relay.Core.Features.Sections.Models;
using Relay.Core.Features.Positions.Models;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Departments.Models;
using Relay.Core.Common;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;
using Department = Relay.Core.Domain.Entities.Department;

namespace Relay.Core.Features.Assignments.Queries.ListAssignments;

public class ListAssignmentsHandler(
    IUnitOfWork unitOfWork,
    IPeopleDirectory directory,
    IAssignmentVisibilityResolver visibility)
    : IRequestHandler<ListAssignmentsQuery, ListAssignmentsResponse>
{
    public async Task<ListAssignmentsResponse> Handle(
        ListAssignmentsQuery request,
        CancellationToken cancellationToken)
    {
        var filters = AssignmentGridFilters.From(request.Request);
        var context = await visibility.ForDepartmentAsync(filters.DepartmentId, cancellationToken);
        var results = await unitOfWork.AssignmentRepository.GetPrimaryByYearWithIncludesAsync(filters, context);

        // A parent the reader cannot open keeps its code and name to itself (SEC-17).
        var visibleParentIds = await unitOfWork.AssignmentRepository.GetVisibleIdsAsync(
            results.Items.Select(i => i.Assignment.ParentId).OfType<int>().Distinct().ToList(), context, cancellationToken);

        var mapper = await ListAssignmentRowMapper.ForRowsAsync(directory, results.Items.Select(i => i.Assignment));
        var rows = new List<ListAssignmentsAssignmentResponse>(results.Items.Count);
        foreach (var item in results.Items)
        {
            var row = await mapper.MapAsync(item.Assignment, item.HasChildren);
            var parentVisible = item.Assignment.ParentId is int parentId && visibleParentIds.Contains(parentId);
            row.ParentCode = parentVisible ? item.Assignment.Parent?.Code : null;
            row.ParentName = parentVisible ? item.Assignment.Parent?.Name : null;
            rows.Add(row);
        }

        await unitOfWork.AssignmentRepository.FillLinkCountsAsync(rows, r => r.Id, (r, n) => r.LinkCount = n, cancellationToken);
        return new ListAssignmentsResponse(rows, results.TotalCount);
    }
}
