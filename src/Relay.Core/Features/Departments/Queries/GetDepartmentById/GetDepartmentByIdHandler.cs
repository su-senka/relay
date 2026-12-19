using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Departments.Mapping;
using Relay.Core.Features.Departments.Models;
using Relay.Core.Features.Departments.Contracts;
using Department = Relay.Core.Domain.Entities.Department;

namespace Relay.Core.Features.Departments.Queries.GetDepartmentById;

public class GetDepartmentByIdHandler(IUnitOfWork unitOfWork, IPeopleDirectory directory, IPersonsMapper personsMapper, IDepartmentsMapper departmentsMapper) : IRequestHandler<GetDepartmentByIdQuery, DepartmentResponse>
{
    public async Task<DepartmentResponse> Handle(GetDepartmentByIdQuery request, CancellationToken cancellationToken)
    {
        var department = await unitOfWork.DepartmentRepository.GetByIdAsync(request.Id)
            ?? throw new ArgumentNullException(nameof(request));

        var bo = new DepartmentDto
        {
            Id = department.Id,
            Code = department.Code,
            Admins = await GetPeopleAsync(department.Admins.Select(x => x.GUID))
        };

        return departmentsMapper.Map(bo);
    }

    private async Task<List<PersonDto>> GetPeopleAsync(IEnumerable<Guid> guids)
    {
        var adminsAdUsers = await Task.WhenAll(guids.Select(directory.GetPersonAsync));
        var adminsBo = adminsAdUsers.Select(personsMapper.ToPersonDto).ToList();

        return adminsBo;
    }
}
