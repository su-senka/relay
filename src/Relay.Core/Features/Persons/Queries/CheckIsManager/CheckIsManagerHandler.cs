using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Persons.Contracts.Queries.CheckIsManager;

namespace Relay.Core.Features.Persons.Queries.CheckIsManager;

public class CheckIsManagerQuery(int departmentId, string userGuid) : IRequest<CheckIsManagerResponse>
{
    public int DepartmentId { get; } = departmentId;
    public string UserGuid { get; } = userGuid;
}

public class CheckIsManagerHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CheckIsManagerQuery, CheckIsManagerResponse>
{
    public async Task<CheckIsManagerResponse> Handle(CheckIsManagerQuery request, CancellationToken cancellationToken)
    {
        var isManager = await unitOfWork.PeopleRepository.IsPersonManagerOrDeputyAsync(new Guid(request.UserGuid), request.DepartmentId);

        return new CheckIsManagerResponse { IsManager = isManager };
    }
}
