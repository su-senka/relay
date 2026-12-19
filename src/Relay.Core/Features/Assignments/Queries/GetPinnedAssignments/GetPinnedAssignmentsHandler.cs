using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Contracts.Queries.ListPinnedAssignments;

namespace Relay.Core.Features.Assignments.Queries.GetPinnedAssignments;

public class GetPinnedAssignmentsHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<GetPinnedAssignmentsQuery, List<PinnedAssignmentResponse>>
{
    public async Task<List<PinnedAssignmentResponse>> Handle(
        GetPinnedAssignmentsQuery request,
        CancellationToken cancellationToken)
    {
        var dtos = await unitOfWork.AssignmentRepository.GetPinnedAssignmentsAsync(new Guid(request.UserId));
        return dtos.Select(d => new PinnedAssignmentResponse { Id = d.Id, Name = d.Name }).ToList();
    }
}
