using Relay.Core.Common.Messaging;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Models;
using Relay.Core.Features.Categories.Models;
using Relay.Core.Features.Sections.Models;
using Relay.Core.Features.Positions.Models;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Departments.Models;
using Relay.Core.Common;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;
using Department = Relay.Core.Domain.Entities.Department;

namespace Relay.Core.Features.Assignments.Queries.ListAssignments;

public class ListAssignmentsHandler(IUnitOfWork unitOfWork, IPeopleDirectory directory, ICurrentUserPrincipal currentUser)
    : IRequestHandler<ListAssignmentsQuery, ListAssignmentsResponse>
{
    public async Task<ListAssignmentsResponse> Handle(
        ListAssignmentsQuery request,
        CancellationToken cancellationToken)
    {
        var filters = ToAssignmentGridFilters(request.Request);
        var results = await unitOfWork.AssignmentRepository.GetPrimaryByYearWithIncludesAsync(filters, ResolveViewer());

        IEnumerable<AssignmentProjection> assignmentsBo = await Task.WhenAll(
            results.Items.Select(i => MapAssignmentToAssignmentProjection(i.Assignment, i.HasChildren)));

        return new ListAssignmentsResponse(assignmentsBo.Select(ToListAssignmentsAssignmentResponse).ToList(), results.TotalCount);
    }

    private AssignmentViewer ResolveViewer()
    {
        var principal = currentUser.Principal;
        if (principal is null)
            return new AssignmentViewer(Guid.Empty, HasDepartmentScope: false);

        principal.TryGetGuid(out var guid);
        var hasDepartmentScope = principal.IsSuperAdmin() || principal.TryGetDepartment(out _);
        return new AssignmentViewer(guid, hasDepartmentScope);
    }

    private static AssignmentGridFilters ToAssignmentGridFilters(ListAssignmentsRequest request)
        => new()
        {
            IsGlobalSearch = request.IsGlobalSearch,
            DepartmentId = request.DepartmentId,
            Year = request.Year,
            Skip = request.Skip,
            Take = request.Take,
            Code = request.Code,
            Name = request.Name,
            States = request.States,
            Sections = request.Sections,
            Categories = request.Categories,
            Solver = request.Solver,
            Coworker = request.Coworker,
            DateCompletedFrom = request.DateCompletedFrom,
            DateCompletedTo = request.DateCompletedTo,
            Description = request.Description,
            TagIds = request.TagIds,
            SortBy = request.SortBy,
            SortDescending = request.SortDescending
        };

    private async Task<AssignmentProjection> MapAssignmentToAssignmentProjection(Assignment source, bool hasChildren)
    {
        var destination = MapBase(source, hasChildren);
        destination.Responsible = await MapPersonBo(source.ResponsibleGuid);
        destination.SolverList = await MapPeopleBo(source.AssignmentPeople, Relationship.Solver);
        destination.Coworkers = await MapPeopleBo(source.AssignmentPeople, Relationship.Coworker);
        destination = MapSections(destination, source.Sections);
        destination = MapCategory(destination, source.Category);
        destination.Departments = (await DepartmentsToDepartmentDtos(source.AssignmentDepartments.Select(x => x.Department))).ToList();
        destination.RowVersion = source.RowVersion;
        return destination;
    }

    private static AssignmentProjection MapBase(Assignment source, bool hasChildren)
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
            Priority = (PriorityBo)source.Priority,
            Level = source.Level,
            Description = source.Description,
            Year = source.Year,
            HasChildren = hasChildren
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

    private static ListAssignmentsAssignmentResponse ToListAssignmentsAssignmentResponse(AssignmentProjection bo)
        => new()
        {
            Id = bo.Id,
            ParentId = bo.ParentId,
            Level = bo.Level,
            Code = bo.Code,
            Name = bo.Name,
            Description = bo.Description,
            State = (ListAssignmentsStateResponse)bo.State,
            Priority = (ListAssignmentsPriorityResponse)bo.Priority,
            DateStarted = bo.DateStarted,
            DateOfExpectedCompletion = bo.DateOfExpectedCompletion,
            PercentFinished = bo.PercentFinished,
            Responsible = bo.Responsible == null ? null : new ListAssignmentsPersonResponse
            {
                GUID = bo.Responsible.Guid,
                DisplayName = bo.Responsible.DisplayName,
                Email = bo.Responsible.Email,
                Username = bo.Responsible.Username
            },
            SolverList = bo.SolverList.Select(s => new ListAssignmentsPersonResponse
            {
                GUID = s.Guid,
                DisplayName = s.DisplayName,
                Email = s.Email,
                Username = s.Username
            }).ToList(),
            Coworkers = bo.Coworkers.Select(c => new ListAssignmentsPersonResponse
            {
                GUID = c.Guid,
                DisplayName = c.DisplayName,
                Email = c.Email,
                Username = c.Username
            }).ToList(),
            Sections = bo.Sections.Select(c => new ListAssignmentsSectionResponse
            {
                Id = c.Id,
                Name = c.Name
            }).ToList(),
            Category = bo.Category == null ? null : new ListAssignmentsCategoryResponse
            {
                Id = bo.Category.Id,
                Name = bo.Category.Name
            },
            Departments = bo.Departments.Select(u => new ListAssignmentsDepartmentResponse
            {
                Id = u.Id,
                Code = u.Code
            }).ToList(),
            HasChildren = bo.HasChildren
        };
}
