using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Departments.Models;

namespace Relay.Core.Features.Departments.Commands.AddAdminToDepartment;

public class AddAdminToDepartmentHandler(IUnitOfWork unitOfWork) : IRequestHandler<AddAdminToDepartmentCommand, Nothing>
{
    public async Task<Nothing> Handle(AddAdminToDepartmentCommand request, CancellationToken cancellationToken)
    {
        var dto = new DepartmentPersonBusinessDto
        {
            PersonGuid = new Guid(request.PersonGuid),
            DepartmentId = request.DepartmentId
        };

        await unitOfWork.PeopleRepository.TryCreateAsync(dto.PersonGuid.ToString());

        var newAdmin = await unitOfWork.PeopleRepository.GetByGuidAsync(dto.PersonGuid);
        var department = await unitOfWork.DepartmentRepository.GetByIdAsync(dto.DepartmentId);

        department.Admins.Add(newAdmin);

        await unitOfWork.DepartmentRepository.UpdateAsync(department);

        return Nothing.Value;
    }
}
