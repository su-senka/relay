using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Sections.Commands.DeleteSection;

public class DeleteSectionCommand(int id) : IRequest
{
    public int Id { get; } = id;
}

public class DeleteSectionHandler(IUnitOfWork unitOfWork) : IRequestHandler<DeleteSectionCommand>
{
    public async Task Handle(DeleteSectionCommand request, CancellationToken cancellationToken)
    {
        var section = await unitOfWork.SectionsRepository.GetByIdAsync(request.Id);

        if (!await AnyAssignmentsAsync(request.Id))
        {
            await unitOfWork.SectionsRepository.DeleteAsync(section);
        }
        else
        {
            throw new Exception("Section cannot be deleted, has assignments");
        }
    }

    public async Task<bool> AnyAssignmentsAsync(int id)
    {
        var hasAssignments = await unitOfWork.SectionsRepository.AnyAssignmentsAsync(id);
        return hasAssignments;
    }
}
