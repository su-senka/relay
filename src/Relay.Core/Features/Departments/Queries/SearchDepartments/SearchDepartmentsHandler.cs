using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Departments.Mapping;
using Relay.Core.Features.Departments.Models;
using Relay.Core.Features.Departments.Contracts;
using Department = Relay.Core.Domain.Entities.Department;

namespace Relay.Core.Features.Departments.Queries.SearchDepartments;

public class SearchDepartmentsHandler(IUnitOfWork unitOfWork, IPeopleDirectory directory, IPersonsMapper personsMapper, IDepartmentsMapper departmentsMapper) : IRequestHandler<SearchDepartmentsQuery, IReadOnlyList<DepartmentResponse>>
{
    public async Task<IReadOnlyList<DepartmentResponse>> Handle(SearchDepartmentsQuery request, CancellationToken cancellationToken)
    {
        var userGuid = new Guid(request.UserGuid);
        var departments = await unitOfWork.DepartmentRepository.SearchByCodeAsync(request.Value, request.AutoCompleteAmount);

        if (!request.IsSuperAdmin)
        {
            departments = departments.Where(x => x.Admins.Any(x => x.GUID == userGuid));
        }

        IEnumerable<DepartmentDto> departmentsBo = [.. await Task.WhenAll(departments.Select(MapDepartmentToDepartmentBo))];

        return departmentsBo.Select(departmentsMapper.Map).ToList();
    }

    public async Task<DepartmentDto> MapDepartmentToDepartmentBo(Department item)
    {
        return new DepartmentDto
        {
            Id = item.Id,
            Code = item.Code,
            DepartmentName = item.DepartmentName,
            Abbreviation = item.Abbreviation,
            Admins = await GetPeopleAsync(item.Admins.Select(x => x.GUID))
        };
    }

    private async Task<List<PersonDto>> GetPeopleAsync(IEnumerable<Guid> guids)
    {
        var adminsAdUsers = await Task.WhenAll(guids.Select(directory.GetPersonAsync));
        var adminsBo = adminsAdUsers.Select(personsMapper.ToPersonDto).ToList();

        return adminsBo;
    }
}
