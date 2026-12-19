using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Positions.Models;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Departments.Models;
using Relay.Core.Common;
using Relay.Core.Features.Positions.Contracts;
using Department = Relay.Core.Domain.Entities.Department;

namespace Relay.Core.Features.Positions.Queries.GetAllPositions;

public class GetAllPositionsHandler(IUnitOfWork unitOfWork, IPeopleDirectory directory) : IRequestHandler<GetAllPositionsQuery, IReadOnlyList<PositionResponse>>
{
    public async Task<IReadOnlyList<PositionResponse>> Handle(GetAllPositionsQuery request, CancellationToken cancellationToken)
    {
        var entities = await unitOfWork.PositionsRepository.GetAllAsync(request.DepartmentId);
        var bos = await Task.WhenAll(entities.Select(ManagerToManagerDto));

        return bos.Select(bo => new PositionResponse
        {
            Id = bo.Id,
            Abbreviation = bo.Abbreviation,
            PositionName = bo.PositionName,
            Manager = bo.Manager == null ? null : new PositionPersonResponse
            {
                DisplayName = bo.Manager.DisplayName,
                GUID = bo.Manager.Guid,
                Username = bo.Manager.Username,
                Email = bo.Manager.Email
            },
            Department = bo.Department == null ? null : new PositionDepartmentResponse
            {
                Id = bo.Department.Id,
                Code = bo.Department.Code,
                DepartmentName = bo.Department.DepartmentName,
                Abbreviation = bo.Department.Abbreviation
            }
        }).ToList();
    }

    public async Task<PositionBo> ManagerToManagerDto(Position source)
    {
        var destination = new PositionBo
        {
            Id = source.Id,
            Abbreviation = source.Abbreviation,
            PositionName = source.PositionName,
            Department = await DepartmentToDepartmentDto(source.Department),
            Manager = await MapPersonBo(source.ManagerGuid)
        };

        return destination;
    }

    public async Task<PersonDto> MapPersonBo(Guid guid)
    {
        var person = await directory.GetPersonAsync(guid);
        var personBo = MapAdUserToPersonBo(person);
        return personBo;
    }

    public async Task<DepartmentDto> DepartmentToDepartmentDto(Department item)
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
        var adminsBo = adminsAdUsers.Select(MapAdUserToPersonBo).ToList();

        return adminsBo;
    }

    public PersonDto MapAdUserToPersonBo(DirectoryPerson activeDirectoryUser)
    {
        var cn = activeDirectoryUser.DisplayName;
        var personBo = new PersonDto
        {
            DisplayName = cn,
            Guid = activeDirectoryUser.Guid,
            Username = activeDirectoryUser.Username,
            Email = activeDirectoryUser.Email
        };

        return personBo;
    }
}
