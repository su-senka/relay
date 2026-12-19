using Relay.Core.Features.Assignments.Queries.Links;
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
using Relay.Core.Features.Tags.Models;
using Relay.Core.Features.Departments.Models;
using Relay.Core.Common;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;
using Department = Relay.Core.Domain.Entities.Department;
using Relay.Core.Features.Assignments.Contracts.Queries.ListPersonalAssignments;

namespace Relay.Core.Features.Assignments.Queries.ListPersonalAssignments;

public class ListPersonalAssignmentsHandler(
    IUnitOfWork unitOfWork, IPeopleDirectory directory, IAssignmentVisibilityResolver visibility)
    : IRequestHandler<ListPersonalAssignmentsQuery, ListPersonalAssignmentsResponse>
{
    public async Task<ListPersonalAssignmentsResponse> Handle(
        ListPersonalAssignmentsQuery request,
        CancellationToken cancellationToken)
    {
        var filters = ToPersonalAssignmentsFilter(request.Request);

        var context = await visibility.ForCallerAsync(cancellationToken);
        var result = await unitOfWork.AssignmentRepository.GetPersonalAssignments(filters, context);

        // A parent the reader cannot open keeps its code and name to itself (SEC-17).
        var visibleParentIds = await unitOfWork.AssignmentRepository.GetVisibleIdsAsync(
            result.Items.Select(a => a.ParentId).OfType<int>().Distinct().ToList(), context, cancellationToken);

        var items = new List<ListPersonalAssignmentsAssignmentsResponse>(result.Items.Count);
        foreach (var assignment in result.Items)
        {
            var item = ToListPersonalAssignmentsAssignmentsResponse(await MapAssignmentToAssignmentDetail(assignment));
            var parentVisible = assignment.ParentId is int parentId && visibleParentIds.Contains(parentId);
            item.ParentCode = parentVisible ? assignment.Parent?.Code : null;
            item.ParentName = parentVisible ? assignment.Parent?.Name : null;
            item.IsLocked = assignment.IsLocked;
            item.CanceledByAncestor = assignment.CanceledByAncestorId is not null;
            items.Add(item);
        }

        await unitOfWork.AssignmentRepository.FillLinkCountsAsync(items, r => r.Id, (r, n) => r.LinkCount = n, cancellationToken);
        return new ListPersonalAssignmentsResponse
        {
            Items = items,
            TotalCount = result.TotalCount,
            PageSize = result.PageSize,
            PageNumber = result.PageNumber
        };
    }

    internal static PersonalAssignmentsFilter ToPersonalAssignmentsFilter(ListPersonalAssingmentsRequest request)
        => new()
        {
            PersonGuid = request.PersonGuid,
            YearFilter = request.YearFilter,
            CodeSearchValue = request.CodeSearchValue,
            NameSearchValue = request.NameSearchValue,
            DescriptionSearchValue = request.DescriptionSearchValue,
            SelectedStates = request.SelectedStates,
            SelectedSectionIds = request.SelectedSectionIds,
            SelectedCategoryIds = request.SelectedCategoryIds,
            SelectedSolverGuid = request.SelectedSolverGuid,
            SelectedCoworkerGuid = request.SelectedCoworkerGuid,
            DateCompletedFrom = request.DateCompletedFrom,
            DateCompletedTo = request.DateCompletedTo,
            SelectedTags = request.SelectedTags ?? [],
            TeamId = request.TeamId,
            AssignmentParticipation = request.AssignmentParticipation,
            Picks = request.Picks,
            Search = request.Search,
            IncludeSubAssignments = request.IncludeSubAssignments,
            CodePrefix = request.CodePrefix,
            SortBy = request.SortBy,
            SortDescending = request.SortDescending,
            Skip = request.Skip,
            Take = request.Take
        };

    private static ListPersonalAssignmentsAssignmentsResponse ToListPersonalAssignmentsAssignmentsResponse(AssignmentDetail bo)
        => new()
        {
            ParentId = bo.ParentId,
            Id = bo.Id,
            Level = bo.Level,
            Code = bo.Code,
            Name = bo.Name,
            State = (ListPersonalAssignmentsStateResponse)bo.State,
            DateStarted = bo.DateStarted,
            DateOfExpectedCompletion = bo.DateOfExpectedCompletion,
            PercentFinished = bo.PercentFinished,
            DateClosed = bo.DateClosed,
            SolverList = bo.SolverList.Select(s => new ListPersonalAssignmentsPersonResponse
            {
                GUID = s.Guid,
                DisplayName = s.DisplayName,
                Email = s.Email,
                Username = s.Username
            }).ToList(),
            Departments = bo.Departments.Select(u => new ListPersonalAssignmentsDepartmentResponse
            {
                Id = u.Id,
                Code = u.Code
            }).ToList()
        };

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
        return destination;
    }

    private static AssignmentDetail MapDetailBase(Assignment source)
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
            DateClosed = source.DateClosed,
            Description = source.Description,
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
        destination.Sections = sections.Select(x => new SectionBo { Id = x.Id, Name = x.Name }).ToList();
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
