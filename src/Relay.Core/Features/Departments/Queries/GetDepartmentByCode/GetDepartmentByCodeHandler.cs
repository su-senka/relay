using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Departments.Mapping;
using Relay.Core.Features.Departments.Models;
using Relay.Core.Features.Departments.Contracts;

namespace Relay.Core.Features.Departments.Queries.GetDepartmentByCode;

public class GetDepartmentByCodeHandler(IUnitOfWork unitOfWork, IPeopleDirectory directory, IPersonsMapper personsMapper, IDepartmentsMapper departmentsMapper) : IRequestHandler<GetDepartmentByCodeQuery, DepartmentResponse>
{
    public async Task<DepartmentResponse> Handle(GetDepartmentByCodeQuery request, CancellationToken cancellationToken)
    {
        // A department code from the login claim that Relay has no department for is a 404, not the 500 the
        // old ArgumentNullException gave.
        var department = await unitOfWork.DepartmentRepository.GetByDepartmentCodeAsync(request.DepartmentCode)
            ?? throw new KeyNotFoundException($"Department {request.DepartmentCode} was not found.");

        var bo = new DepartmentDto
        {
            Id = department.Id,
            Code = department.Code,
            DepartmentName = department.DepartmentName,
            Abbreviation = department.Abbreviation,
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
