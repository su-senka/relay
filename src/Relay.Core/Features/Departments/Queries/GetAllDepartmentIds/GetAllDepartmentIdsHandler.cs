using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Departments.Queries.GetAllDepartmentIds;

public class GetAllDepartmentIdsHandler(IUnitOfWork unitOfWork) : IRequestHandler<GetAllDepartmentIdsQuery, IReadOnlyList<int>>
{
    public async Task<IReadOnlyList<int>> Handle(GetAllDepartmentIdsQuery request, CancellationToken cancellationToken)
    {
        var ids = await unitOfWork.DepartmentRepository.GetAllIdsAsync(request.Filter);

        return ids.ToList();
    }
}
