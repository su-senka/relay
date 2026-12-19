using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Departments.Mapping;
using Relay.Core.Features.Departments.Models;
using Relay.Core.Features.Departments.Contracts;

namespace Relay.Core.Features.Departments.Queries.GetUsersDepartment;

public class GetUsersDepartmentHandler(IUnitOfWork unitOfWork, IPeopleDirectory directory, IPersonsMapper personsMapper, IDepartmentsMapper departmentsMapper) : IRequestHandler<GetUsersDepartmentQuery, DepartmentResponse?>
{
    public async Task<DepartmentResponse?> Handle(GetUsersDepartmentQuery request, CancellationToken cancellationToken)
    {
        var userGuid = new Guid(request.UserGuid);

        var department = await unitOfWork.DepartmentRepository.GetUsersDepartmentAsync(userGuid);

        var departmentBo = department == null
            ? null
            : new DepartmentDto
            {
                Id = department.Id,
                Code = department.Code,
                Admins = await GetPeopleAsync(department.Admins.Select(x => x.GUID)),
                Config = new ConfigBo { Id = department.Configuration.Id, AuthorizeAssignment = department.Configuration.AuthorizeAssignmentAccess }
            };

        return departmentBo == null ? null : departmentsMapper.Map(departmentBo);
    }

    private async Task<List<PersonDto>> GetPeopleAsync(IEnumerable<Guid> guids)
    {
        var adminsAdUsers = await Task.WhenAll(guids.Select(directory.GetPersonAsync));
        var adminsBo = adminsAdUsers.Select(personsMapper.ToPersonDto).ToList();

        return adminsBo;
    }
}
