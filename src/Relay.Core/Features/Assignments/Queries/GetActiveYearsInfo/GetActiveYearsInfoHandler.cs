using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Models;

namespace Relay.Core.Features.Assignments.Queries.GetActiveYearsInfo;

public class GetActiveYearsInfoHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<GetActiveYearsInfoQuery, IEnumerable<YearInfo>>
{
    public async Task<IEnumerable<YearInfo>> Handle(
        GetActiveYearsInfoQuery request,
        CancellationToken cancellationToken)
    {
        var years = await unitOfWork.AssignmentRepository.GetActiveYearsAsync(request.DepartmentId);
        var result = new List<YearInfo>();
        foreach (var year in years)
        {
            result.Add(new YearInfo
            {
                Year = year,
                TotalPrimary = await unitOfWork.AssignmentRepository.CountPrimaryByYearAsync(year, request.DepartmentId),
                TotalSecondary = await unitOfWork.AssignmentRepository.CountSecondaryByYearAsync(year, request.DepartmentId),
                TotalUnclosed = await unitOfWork.AssignmentRepository.CountYearsLateAssignmentsAsync(year, request.DepartmentId)
            });
        }
        return result;
    }
}
