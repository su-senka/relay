using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Contracts.Queries.GetCompletionTrend;

namespace Relay.Core.Features.Assignments.Queries.GetCompletionTrend;

public class GetCompletionTrendHandler(IUnitOfWork unitOfWork, IAssignmentVisibilityResolver visibility)
    : IRequestHandler<GetCompletionTrendQuery, GetCompletionTrendResponse>
{
    public async Task<GetCompletionTrendResponse> Handle(GetCompletionTrendQuery request, CancellationToken cancellationToken)
    {
        var context = await visibility.ForDepartmentAsync(request.DepartmentId, cancellationToken);
        var completed = await unitOfWork.AssignmentRepository.GetMonthlyCompletionCountsAsync(
            request.DepartmentId, request.Year, context);
        var created = await unitOfWork.AssignmentRepository.GetMonthlyCreationCountsAsync(
            request.DepartmentId, request.Year, context);

        var months = Enumerable.Range(1, 12)
            .Select(m => new CompletionTrendMonth(m, completed.GetValueOrDefault(m), created.GetValueOrDefault(m)))
            .ToList();

        return new GetCompletionTrendResponse { Months = months };
    }
}
