using Relay.Core.Contracts.People;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Extensions;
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

/// <summary>
/// One list row from an assignment loaded with the list includes: the shape every table shows
/// (the list, a parent's children, the tree of matches). People are resolved through AD.
/// <para>
/// No description: no table shows it, and as rich text it can outweigh the rest of the row many
/// times over. The inspector and the detail page read it from the detail.
/// </para>
/// </summary>
public sealed class ListAssignmentRowMapper(IPeopleDirectory directory)
{
    private readonly Dictionary<Guid, DirectoryPerson> _people = [];

    /// <summary>
    /// A mapper for these rows with their people asked for in one go, not one AD search per
    /// person: a page of the tree of matches names hundreds of people.
    /// </summary>
    public static async Task<ListAssignmentRowMapper> ForRowsAsync(IPeopleDirectory directory, IEnumerable<Assignment> rows)
    {
        var mapper = new ListAssignmentRowMapper(directory);
        var guids = rows
            .SelectMany(a => a.AssignmentPeople.Select(p => p.PersonGuid)
                .Append(a.ResponsibleGuid)
                .Concat(a.AssignmentDepartments.SelectMany(u => u.Department?.Admins.Select(x => x.GUID) ?? [])))
            .ToHashSet();
        if (guids.Count == 0)
            return mapper;

        foreach (var person in await directory.GetPeopleAsync(guids))
        {
            if (Guid.TryParse(person.Guid, out var guid))
                mapper._people[guid] = person;
        }

        return mapper;
    }

    public Task<ListAssignmentsAssignmentResponse> MapAsync(Assignment source, bool hasChildren)
        => MapAsync<ListAssignmentsAssignmentResponse>(source, hasChildren);

    /// <summary>The same row as a richer row type, e.g. a row of the tree of matches.</summary>
    public async Task<T> MapAsync<T>(Assignment source, bool hasChildren) where T : ListAssignmentsAssignmentResponse, new()
        => ToListAssignmentsAssignmentResponse<T>(await MapAssignmentToAssignmentProjection(source, hasChildren));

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
            Level = source.Level,
            Description = string.Empty,
            Year = source.Year,
            HasChildren = hasChildren,
            IsLocked = source.IsLocked,
            IsTransfered = source.IsTransfered,
            CanceledByAncestor = source.CanceledByAncestorId is not null,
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

    /// <summary>Someone the batch left out (not in AD, or its search failed) is asked for alone.</summary>
    private Task<DirectoryPerson> Person(Guid guid)
        => _people.TryGetValue(guid, out var person) ? Task.FromResult(person) : directory.GetPersonAsync(guid);

    private async Task<PersonDto> MapPersonBo(Guid guid)
    {
        var person = await Person(guid);
        return ToPersonDto(person);
    }

    private async Task<List<PersonDto>> MapPeopleBo(IEnumerable<AssignmentPerson> source, Relationship relationship)
    {
        var filtered = source.Where(x => x.Relationship == relationship);
        var directoryPeople = await Task.WhenAll(filtered.ToList().ConvertAll(x => Person(x.PersonGuid)));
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
        var directoryPeople = await Task.WhenAll(guids.Select(Person));
        return directoryPeople.Select(ToPersonDto).ToList();
    }

    private static PersonDto ToPersonDto(DirectoryPerson u) => new()
    {
        DisplayName = u.DisplayName,
        Guid = u.Guid,
        Username = u.Username,
        Email = u.Email
    };

    private static T ToListAssignmentsAssignmentResponse<T>(AssignmentProjection bo) where T : ListAssignmentsAssignmentResponse, new()
        => new()
        {
            Id = bo.Id,
            ParentId = bo.ParentId,
            Level = bo.Level,
            Code = bo.Code,
            Name = bo.Name,
            Description = bo.Description,
            State = (ListAssignmentsStateResponse)bo.State,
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
            HasChildren = bo.HasChildren,
            IsLocked = bo.IsLocked,
            IsTransfered = bo.IsTransfered,
            CanceledByAncestor = bo.CanceledByAncestor,
        };
}
