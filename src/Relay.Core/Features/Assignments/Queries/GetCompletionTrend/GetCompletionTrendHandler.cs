using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Contracts.Queries.GetCompletionTrend;

namespace Relay.Core.Features.Assignments.Queries.GetCompletionTrend;

public class GetCompletionTrendHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<GetCompletionTrendQuery, GetCompletionTrendResponse>
{
    public async Task<GetCompletionTrendResponse> Handle(GetCompletionTrendQuery request, CancellationToken cancellationToken)
    {
        var byMonth = await unitOfWork.AssignmentRepository.GetMonthlyCompletionCountsAsync(request.DepartmentId, request.Year);

        var months = Enumerable.Range(1, 12)
            .Select(m => new CompletionTrendMonth(m, byMonth.TryGetValue(m, out var count) ? count : 0))
            .ToList();

        return new GetCompletionTrendResponse { Months = months };
    }
}
