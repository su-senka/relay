using Relay.Core.Features.Assignments.Queries.Links;
using System.Globalization;
using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignmentsTree;
using Relay.Core.Features.Assignments.Models;
using Relay.Core.Features.Assignments.Queries.ListAssignments;
using Relay.Core.Features.Assignments.Queries.ListPersonalAssignments;

namespace Relay.Core.Features.Assignments.Queries.ListAssignmentsTree;

public class ListAssignmentsTreeHandler(
    IUnitOfWork unitOfWork,
    IPeopleDirectory directory,
    IAssignmentVisibilityResolver visibility)
    : IRequestHandler<ListAssignmentsTreeQuery, ListAssignmentsTreeResponse>,
      IRequestHandler<ListPersonalAssignmentsTreeQuery, ListAssignmentsTreeResponse>
{
    public async Task<ListAssignmentsTreeResponse> Handle(ListAssignmentsTreeQuery request, CancellationToken cancellationToken)
    {
        var filters = AssignmentGridFilters.From(request.Request);
        var context = await visibility.ForDepartmentAsync(filters.DepartmentId, cancellationToken);
        var page = await unitOfWork.AssignmentRepository.GetGridTreeAsync(filters, context, cancellationToken);
        return await MapAsync(page, filters.Search);
    }

    public async Task<ListAssignmentsTreeResponse> Handle(ListPersonalAssignmentsTreeQuery request, CancellationToken cancellationToken)
    {
        var filters = ListPersonalAssignmentsHandler.ToPersonalAssignmentsFilter(request.Request);
        var context = await visibility.ForCallerAsync(cancellationToken);
        var page = await unitOfWork.AssignmentRepository.GetPersonalTreeAsync(filters, context, cancellationToken);
        return await MapAsync(page, filters.Search);
    }

    private async Task<ListAssignmentsTreeResponse> MapAsync(AssignmentTreePage page, string? search)
    {
        var mapper = await ListAssignmentRowMapper.ForRowsAsync(directory, page.Nodes.Select(n => n.Assignment).OfType<Assignment>());
        var rows = new List<ListAssignmentsTreeRowResponse>(page.Nodes.Count);
        foreach (var node in page.Nodes)
        {
            var row = node.Assignment is { } assignment
                ? await mapper.MapAsync<ListAssignmentsTreeRowResponse>(assignment, node.HasChildren)
                : new ListAssignmentsTreeRowResponse();
            row.Id = node.Id;
            row.ParentId = node.ParentId;
            row.HasChildren = node.HasChildren;
            row.Depth = node.Depth;
            row.Matches = node.Matches;
            row.Hidden = node.Assignment is null;
            if (node.Matches && !string.IsNullOrWhiteSpace(search) && node.Assignment is { } found
                && !InName(found.Name, search) && !InCode(found.Code, search))
            {
                row.MatchedInAttachment = node.MatchedInAttachment;
                row.MatchedInDescription = !node.MatchedInAttachment;
            }
            rows.Add(row);
        }

        // A hidden ancestor shows nothing about itself, links included.
        await unitOfWork.AssignmentRepository.FillLinkCountsAsync(
            rows.Where(r => !r.Hidden).ToList(), r => r.Id, (r, n) => r.LinkCount = n);
        return new ListAssignmentsTreeResponse(rows, page.RootCount, page.RootsTaken, page.MatchCount);
    }

    // The same tests the search runs in SQL: case and accents ignored, the number without spaces.
    private static bool InName(string name, string search)
        => CultureInfo.InvariantCulture.CompareInfo.IndexOf(
            name, search.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

    private static bool InCode(string code, string search)
        => code.Replace(" ", string.Empty).Contains(
            search.Trim().Replace(" ", string.Empty), StringComparison.OrdinalIgnoreCase);
}
