using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Commands.ReviewAssignment;
using Relay.Core.Features.Assignments.Models;
using Relay.Core.Features.Categories.Models;
using Relay.Core.Features.Sections.Models;
using Relay.Core.Features.Positions.Models;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Tags.Models;
using Relay.Core.Features.Departments.Models;
using Relay.Core.Common;
using Department = Relay.Core.Domain.Entities.Department;

namespace Relay.Core.Features.Assignments.Queries.GetAssignmentDetail;

public class GetAssignmentDetailHandler(IUnitOfWork unitOfWork, IPeopleDirectory directory, IAssignmentVisibilityResolver visibility)
    : IRequestHandler<GetAssignmentDetailQuery, AssignmentDetail>
{
    public async Task<AssignmentDetail> Handle(
        GetAssignmentDetailQuery request,
        CancellationToken cancellationToken)
    {
        await visibility.EnsureVisibleAsync(request.Id, cancellationToken);
        var assignment = await unitOfWork.AssignmentRepository.GetDetailByIdAsync(request.Id);
        return await MapAssignmentToAssignmentDetail(assignment);
    }

    private async Task<AssignmentDetail> MapAssignmentToAssignmentDetail(Assignment source)
    {
        var destination = MapDetailBase(source);
        destination.Responsible = await MapPersonBo(source.ResponsibleGuid);
        destination.SolverList = await MapPeopleBo(source.AssignmentPeople, Relationship.Solver);
        destination = await MapCreatedBy(source.CreatedByGuid, destination);
        destination = await MapDetailCoworkers(source.AssignmentPeople, destination);
        destination = await MapDetailInformed(source.AssignmentPeople, destination);
        destination = MapDetailSections(source.Sections, destination);
        destination.Departments = (await DepartmentsToDepartmentDtos(source.AssignmentDepartments.Select(x => x.Department))).ToList();
        destination = MapDetailCategory(source.Category, destination);
        destination.Tags = source.Tags.Select(t => new TagBo { Id = t.Id, Name = t.Name }).ToList();
        destination.LockedBy = source.LockedByGuid is null ? null : await MapPersonBo(source.LockedByGuid.Value);
        destination.Position = source.Position is not { } function ? null : new AssignmentPositionDto
        {
            Id = function.Id,
            Abbreviation = function.Abbreviation,
            PositionName = function.PositionName,
            Manager = await MapPersonBo(function.ManagerGuid),
        };
        destination.HasChildren = await unitOfWork.AssignmentRepository.HasChildrenAsync(source.Id);
        if (destination.HasChildren && source.State is State.Ongoing or State.InReview)
            destination.OpenDescendantCount = await unitOfWork.AssignmentRepository.CountOpenDescendantsAsync(source.Id);
        if (source.CanceledByAncestorId is int ancestorId
            && await unitOfWork.AssignmentRepository.TryGetByIdAsync(ancestorId) is { } ancestor)
            destination.CanceledByAncestor = await visibility.IsVisibleAsync(ancestorId)
                ? new AncestorRefDto { Id = ancestor.Id, Code = ancestor.Code, Name = ancestor.Name }
                : new AncestorRefDto();
        destination.IsReadyForReview = await ReviewReadiness.CanBeSubmittedAsync(unitOfWork.AssignmentRepository, source);
        return destination;
    }

    private static AssignmentDetail MapDetailBase(Assignment source)
        => new()
        {
            Id = source.Id,
            ParentId = source.ParentId,
            Code = source.Code,
            Name = source.Name,
            Year = source.Year,
            State = (AssignmentState)source.State,
            DateStarted = source.DateStarted,
            DateOfExpectedCompletion = source.DateOfExpectedCompletion,
            PercentFinished = source.PercentFinished,
            Level = source.Level,
            Depth = source.HierarchyPath.GetLevel(),
            DateClosed = source.DateClosed,
            DateCreated = source.DateCreated,
            PrimaryDepartmentId = source.PrimaryDepartmentId,
            Description = source.Description,
            IsLocked = source.IsLocked,
            IsTransfered = source.IsTransfered,
            LockedAtUtc = source.LockedAtUtc,
            RowVersion = source.RowVersion
        };

    private static AssignmentDetail MapDetailCategory(Category? source, AssignmentDetail destination)
    {
        if (source == null)
            return destination;
        destination.Category = new CategoryBo { Id = source.Id, Name = source.Name };
        return destination;
    }

    private static AssignmentDetail MapDetailSections(IEnumerable<Section> sections, AssignmentDetail destination)
    {
        destination.Sections = sections.Select(x => new SectionBo { Id = x.Id, Name = x.Name, DepartmentId = x.DepartmentId }).ToList();
        return destination;
    }

    private async Task<AssignmentDetail> MapDetailInformed(IEnumerable<AssignmentPerson> source, AssignmentDetail destination)
    {
        var informed = source.Where(x => x.Relationship == Relationship.Informed);
        foreach (var informedPerson in informed)
        {
            var personAd = await directory.GetPersonAsync(informedPerson.PersonGuid);
            destination.Informed.Add(ToPersonDto(personAd));
        }
        return destination;
    }

    private async Task<AssignmentDetail> MapDetailCoworkers(IEnumerable<AssignmentPerson> source, AssignmentDetail destination)
    {
        var coworkers = source.Where(x => x.Relationship == Relationship.Coworker);
        foreach (var coworker in coworkers)
        {
            var personAd = await directory.GetPersonAsync(coworker.PersonGuid);
            destination.Coworkers.Add(ToPersonDto(personAd));
        }
        return destination;
    }

    private async Task<AssignmentDetail> MapCreatedBy(Guid createdByGuid, AssignmentDetail destination)
    {
        if (createdByGuid == Guid.Empty)
        {
            destination.CreatedBy = new PersonDto { DisplayName = "Nenalezeno", Guid = Guid.Empty.ToString(), Username = "nenalezeno" };
            return destination;
        }
        var createdByPersonAd = await directory.GetPersonAsync(createdByGuid);
        destination.CreatedBy = ToPersonDto(createdByPersonAd);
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
            DepartmentName = item.DepartmentName,
            Abbreviation = item.Abbreviation,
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
