using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Department = Relay.Core.Domain.Entities.Department;

namespace Relay.Core.Features.Departments.Commands.CreateDepartment;

public class CreateDepartmentHandler(IUnitOfWork unitOfWork) : IRequestHandler<CreateDepartmentCommand, int>
{
    public async Task<int> Handle(CreateDepartmentCommand request, CancellationToken cancellationToken)
    {
        var department = new Department
        {
            Code = request.Code,
            DepartmentName = request.DepartmentName,
            Abbreviation = request.Abbreviation,
            Configuration = new Configuration()
        };

        await unitOfWork.DepartmentRepository.AddAsync(department);

        return department.Id;
    }
}
