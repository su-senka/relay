using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Sections.Models;

namespace Relay.Core.Features.Sections.Commands.CreateSection;

public class CreateSectionCommand(string name, int departmentId) : IRequest
{
    public string Name { get; } = name;
    public int DepartmentId { get; } = departmentId;
}

public class CreateSectionHandler(IUnitOfWork unitOfWork) : IRequestHandler<CreateSectionCommand>
{
    public async Task Handle(CreateSectionCommand request, CancellationToken cancellationToken)
    {
        var bo = new DepartmentSectionBo { Name = request.Name, DepartmentId = request.DepartmentId };

        var section = new Section
        {
            DepartmentId = bo.DepartmentId,
            Name = bo.Name
        };

        await unitOfWork.SectionsRepository.AddAsync(section);
    }
}
