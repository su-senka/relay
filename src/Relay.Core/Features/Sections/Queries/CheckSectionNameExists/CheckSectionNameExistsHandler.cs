using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Sections.Contracts.Queries.CheckSectionNameExists;

namespace Relay.Core.Features.Sections.Queries.CheckSectionNameExists;

public class CheckSectionNameExistsQuery(string name, int departmentId) : IRequest<CheckSectionNameExistsResponse>
{
    public string Name { get; } = name;
    public int DepartmentId { get; } = departmentId;
}

public class CheckSectionNameExistsHandler(IUnitOfWork unitOfWork) : IRequestHandler<CheckSectionNameExistsQuery, CheckSectionNameExistsResponse>
{
    public async Task<CheckSectionNameExistsResponse> Handle(CheckSectionNameExistsQuery request, CancellationToken cancellationToken)
    {
        var exists = await unitOfWork.SectionsRepository.Async(request.Name, request.DepartmentId);

        return new CheckSectionNameExistsResponse { Exists = exists };
    }
}
