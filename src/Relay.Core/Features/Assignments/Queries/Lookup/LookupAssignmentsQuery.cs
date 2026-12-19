using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Contracts.Links;
using Relay.Core.Features.Refs;

namespace Relay.Core.Features.Assignments.Queries.Lookup;

/// <summary>
/// The `#` suggestions in the editor: tasks the caller may open of the department
/// chosen in the sidebar, any level and year, by number or part of the
/// title; the number typed first. <paramref name="ExcludeId"/> is the task being written in: a task
/// doesn't reference itself.
/// </summary>
public record LookupAssignmentsQuery(string Term, int DepartmentId, int? ExcludeId = null, int Take = LookupAssignmentsQuery.DefaultTake)
    : IRequest<List<LinkedAssignmentResponse>>
{
    public const int DefaultTake = 10;
    public const int MaxTake = 20;
}

public sealed class LookupAssignmentsHandler(IUnitOfWork unitOfWork, IAssignmentVisibilityResolver visibility, IRefScope scope)
    : IRequestHandler<LookupAssignmentsQuery, List<LinkedAssignmentResponse>>
{
    public async Task<List<LinkedAssignmentResponse>> Handle(LookupAssignmentsQuery request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Term))
            return [];

        var take = Math.Clamp(request.Take, 1, LookupAssignmentsQuery.MaxTake);
        var departments = await scope.ReferenceableDepartmentIdsAsync(request.DepartmentId, cancellationToken);
        var context = await visibility.ForCallerAsync(cancellationToken);
        int[] excluded = request.ExcludeId is int self ? [self] : [];
        var found = await unitOfWork.AssignmentRepository.SearchVisibleAsync(request.Term, take, excluded, departments, context, cancellationToken);

        return found.Select(c => new LinkedAssignmentResponse
        {
            Id = c.Id,
            Code = c.Code,
            Name = c.Name,
            State = (AssignmentState)c.State,
            DateOfExpectedCompletion = c.DateOfExpectedCompletion,
            Year = c.Year,
            DepartmentAbbreviation = c.DepartmentAbbreviation,
            CanceledByAncestor = c.CanceledByAncestor,
        }).ToList();
    }
}
