using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Contracts.Excel;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Models;
using Relay.Core.Features.Categories.Models;
using Relay.Core.Features.Sections.Models;
using Relay.Core.Features.Positions.Models;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Tags.Models;
using Relay.Core.Features.Departments.Models;
using Relay.Core.Common;
using Department = Relay.Core.Domain.Entities.Department;

namespace Relay.Core.Features.Assignments.Queries.ExportLateAssignments;

public class ExportLateAssignmentsHandler(IUnitOfWork unitOfWork, IPeopleDirectory directory, IExcelService excelService)
    : IRequestHandler<ExportLateAssignmentsQuery, FileStreamResult>
{
    public async Task<FileStreamResult> Handle(
        ExportLateAssignmentsQuery request,
        CancellationToken cancellationToken)
    {
        var assignments = await unitOfWork.AssignmentRepository.GetYearsLateAssignmentsAsync(
            request.Filters.Year,
            request.Filters.DepartmentId,
            request.Filters.SectionId,
            request.Filters.PageNumber,
            request.Filters.PageSize,
            false);

        var assignmentDetails = (await MapLateAssignments(assignments)).LateAssignments.ToList();

        var sheetName = "late_assignments";

        if (request.Filters.SectionId is not 0)
        {
            var section = await unitOfWork.SectionsRepository.GetByIdAsync(request.Filters.SectionId);
            sheetName = sheetName + $"_{section.Name}";
        }

        var selectedData = assignmentDetails.Select(x => new
        {
            Code = x.Code.SeparateCodeForView(),
            Name = x.Name,
            Sections = string.Join("; ", x.Sections.Select(sectionBo => sectionBo.Name)),
            DueDate = $"{x.DateOfExpectedCompletion.ToCustomFormat()}",
            StartDate = x.DateStarted.ToCustomFormat(),
            DaysOverdue = Math.Abs((x.DateOfExpectedCompletion - DateTime.UtcNow).Days),
            Solvers = string.Join("; ", x.SolverList.Select(personBo => personBo.DisplayName)),
            Coworkers = string.Join("; ", x.Coworkers.Select(personBo => personBo.DisplayName)),
            Informed = string.Join("; ", x.Informed.Select(personBo => personBo.DisplayName)),
            PercentComplete = x.PercentFinished.ToString() + '%'
        });

        return excelService.ExportToExcel(selectedData, sheetName);
    }

    private async Task<SectionStatistics> MapLateAssignments(IEnumerable<Assignment> assignments)
    {
        IEnumerable<AssignmentDetail> assignmentDetailBos = await Task.WhenAll(assignments.Select(MapAssignmentToAssignmentDetail));
        return new SectionStatistics { LateAssignments = assignmentDetailBos };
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
            Priority = (PriorityBo)source.Priority,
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
            var directoryPerson = await directory.GetPersonAsync(informedPerson.PersonGuid);
            destination.Informed.Add(ToPersonDto(directoryPerson));
        }
        return destination;
    }

    private async Task<AssignmentDetail> MapDetailCoworkers(IEnumerable<AssignmentPerson> source, AssignmentDetail destination)
    {
        var coworkers = source.Where(x => x.Relationship == Relationship.Coworker);
        foreach (var coworker in coworkers)
        {
            var directoryPerson = await directory.GetPersonAsync(coworker.PersonGuid);
            destination.Coworkers.Add(ToPersonDto(directoryPerson));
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
        var createdByDirectoryPerson = await directory.GetPersonAsync(createdByGuid);
        destination.CreatedBy = ToPersonDto(createdByDirectoryPerson);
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
