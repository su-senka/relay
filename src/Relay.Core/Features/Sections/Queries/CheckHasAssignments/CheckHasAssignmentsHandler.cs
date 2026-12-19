using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Sections.Contracts.Queries.CheckHasAssignments;

namespace Relay.Core.Features.Sections.Queries.CheckHasAssignments;

public class CheckHasAssignmentsQuery(int id) : IRequest<CheckHasAssignmentsResponse>
{
    public int Id { get; } = id;
}

public class CheckHasAssignmentsHandler(IUnitOfWork unitOfWork) : IRequestHandler<CheckHasAssignmentsQuery, CheckHasAssignmentsResponse>
{
    public async Task<CheckHasAssignmentsResponse> Handle(CheckHasAssignmentsQuery request, CancellationToken cancellationToken)
    {
        var hasAssignments = await unitOfWork.SectionsRepository.AnyAssignmentsAsync(request.Id);

        return new CheckHasAssignmentsResponse { HasAssignments = hasAssignments };
    }
}
