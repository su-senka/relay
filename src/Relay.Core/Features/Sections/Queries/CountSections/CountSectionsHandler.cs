using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Sections.Contracts.Queries.CountSections;

namespace Relay.Core.Features.Sections.Queries.CountSections;

public class CountSectionsQuery(int departmentId) : IRequest<CountSectionsResponse>
{
    public int DepartmentId { get; } = departmentId;
}

public class CountSectionsHandler(IUnitOfWork unitOfWork) : IRequestHandler<CountSectionsQuery, CountSectionsResponse>
{
    public async Task<CountSectionsResponse> Handle(CountSectionsQuery request, CancellationToken cancellationToken)
    {
        var count = await unitOfWork.SectionsRepository.CountDepartmentsAsync(request.DepartmentId);

        return new CountSectionsResponse { Count = count };
    }
}
