using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Sections.Models;

namespace Relay.Core.Features.Sections.Commands.UpdateSection;

public class UpdateSectionCommand(int id, string name) : IRequest
{
    public int Id { get; } = id;
    public string Name { get; } = name;
}

public class UpdateSectionHandler(IUnitOfWork unitOfWork) : IRequestHandler<UpdateSectionCommand>
{
    public async Task Handle(UpdateSectionCommand request, CancellationToken cancellationToken)
    {
        var bo = new SectionBo { Id = request.Id, Name = request.Name };

        var ctr = await unitOfWork.SectionsRepository.GetByIdAsync(bo.Id);
        ctr.Name = bo.Name;

        await unitOfWork.SectionsRepository.UpdateAsync(ctr);
    }
}
