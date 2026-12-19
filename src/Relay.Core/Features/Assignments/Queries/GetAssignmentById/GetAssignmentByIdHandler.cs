using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Models;
using Relay.Core.Features.Categories.Models;
using Relay.Core.Features.Sections.Models;
using Relay.Core.Features.Positions.Models;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Departments.Models;
using Relay.Core.Common;
using Relay.Core.Features.Assignments.Contracts;
using Department = Relay.Core.Domain.Entities.Department;

namespace Relay.Core.Features.Assignments.Queries.GetAssignmentById;

public class GetAssignmentByIdHandler(IUnitOfWork unitOfWork, IPeopleDirectory directory, IAssignmentVisibilityResolver visibility)
    : IRequestHandler<GetAssignmentByIdQuery, AssignmentResponse>
{
    public async Task<AssignmentResponse> Handle(GetAssignmentByIdQuery request, CancellationToken cancellationToken)
    {
        await visibility.EnsureVisibleAsync(request.Id, cancellationToken);
        var assignment = await unitOfWork.AssignmentRepository.GetDetailByIdAsync(request.Id);

        var bo = await MapAssignmentToAssignmentProjection(assignment);

        return new AssignmentResponse
        {
            Id = bo.Id,
            ParentId = bo.ParentId,
            Level = bo.Level,
            Code = bo.Code,
            Name = bo.Name,
            Description = bo.Description,
            State = (int)bo.State,
            ResponsibleGuid = bo.Responsible?.Guid,
            DateStarted = bo.DateStarted,
            DateOfExpectedCompletion = bo.DateOfExpectedCompletion,
            PercentFinished = bo.PercentFinished,
            CategoryId = bo.Category?.Id,
            Year = bo.Year,
            RowVersion = bo.RowVersion
        };
    }

    private async Task<AssignmentProjection> MapAssignmentToAssignmentProjection(Assignment source)
    {
        var destination = MapBase(source);
        destination.Responsible = await MapPersonBo(source.ResponsibleGuid);
        destination.SolverList = await MapPeopleBo(source.AssignmentPeople, Relationship.Solver);
        destination.Coworkers = await MapPeopleBo(source.AssignmentPeople, Relationship.Coworker);
        destination = MapSections(destination, source.Sections);
        destination = MapCategory(destination, source.Category);
        destination.Departments = (await DepartmentsToDepartmentDtos(source.AssignmentDepartments.Select(x => x.Department))).ToList();
        destination.RowVersion = source.RowVersion;
        return destination;
    }

    private static AssignmentProjection MapBase(Assignment source)
        => new()
        {
            Id = source.Id,
            ParentId = source.ParentId,
            Code = source.Code,
            Name = source.Name,
            State = (AssignmentState)source.State,
            DateStarted = source.DateStarted,
            DateOfExpectedCompletion = source.DateOfExpectedCompletion,
            PercentFinished = source.PercentFinished,
            Level = source.Level,
            Description = source.Description,
            Year = source.Year,
            IsLocked = source.IsLocked
        };

    private static AssignmentProjection MapSections(AssignmentProjection destination, IEnumerable<Section> sections)
    {
        destination.Sections = sections.Select(x => new SectionBo { Name = x.Name, Id = x.Id }).ToList();
        return destination;
    }

    private static AssignmentProjection MapCategory(AssignmentProjection destination, Category? source)
    {
        destination.Category = source != null ? new CategoryBo { Id = source.Id, Name = source.Name } : null;
        return destination;
    }

    private async Task<PersonDto> MapPersonBo(Guid guid)
    {
        var person = await directory.GetPersonAsync(guid);
        return ToPersonDto(person);
    }

    private async Task<List<PersonDto>> MapPeopleBo(IEnumerable<AssignmentPerson> source, Relationship relationship)
    {
        var filtered = source.Where(x => x.Relationship == relationship);
        var directoryPeople = await Task.WhenAll(filtered.ToList().ConvertAll(x => directory.GetPersonAsync(x.PersonGuid)));
        return directoryPeople.Select(ToPersonDto).ToList();
    }

    private async Task<IEnumerable<DepartmentDto>> DepartmentsToDepartmentDtos(IEnumerable<Department> departments)
        => [.. await Task.WhenAll(departments.Select(DepartmentToDepartmentDto))];

    private async Task<DepartmentDto> DepartmentToDepartmentDto(Department item)
        => new()
        {
            Id = item.Id,
            Code = item.Code,
            Admins = await GetPeopleAsync(item.Admins.Select(x => x.GUID))
        };

    private async Task<List<PersonDto>> GetPeopleAsync(IEnumerable<Guid> guids)
    {
        var directoryPeople = await Task.WhenAll(guids.Select(directory.GetPersonAsync));
        return directoryPeople.Select(ToPersonDto).ToList();
    }

    private static PersonDto ToPersonDto(DirectoryPerson u) => new()
    {
        DisplayName = u.DisplayName,
        Guid = u.Guid,
        Username = u.Username,
        Email = u.Email
    };
}
