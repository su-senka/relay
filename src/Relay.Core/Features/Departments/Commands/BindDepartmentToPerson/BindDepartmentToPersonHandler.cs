using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Departments.Models;

namespace Relay.Core.Features.Departments.Commands.BindDepartmentToPerson;

public class BindDepartmentToPersonHandler(IUnitOfWork unitOfWork, IPersonsMapper personsMapper, IPeopleDirectory directory, IPersonSignInSync signInSync) : IRequestHandler<BindDepartmentToPersonCommand, Nothing>
{
    public async Task<Nothing> Handle(BindDepartmentToPersonCommand request, CancellationToken cancellationToken)
    {
        var dto = new DepartmentPersonBusinessDto
        {
            PersonGuid = new Guid(request.PersonGuid),
            DepartmentId = request.DepartmentId
        };

        var person = await unitOfWork.PeopleRepository.GetByGuidAsync(dto.PersonGuid);
        var department = await unitOfWork.DepartmentRepository.GetByIdAsync(dto.DepartmentId);

        person.DepartmentId = department.Id;
        await unitOfWork.PeopleRepository.UpdateAsync(person);
        signInSync.Forget(person.GUID);
        await DepartmentToDepartmentDto(department);

        return Nothing.Value;
    }

    public async Task<DepartmentDto> DepartmentToDepartmentDto(Domain.Entities.Department item)
    {
        return new DepartmentDto
        {
            Id = item.Id,
            Code = item.Code,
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
