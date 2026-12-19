using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Contracts.Excel;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Contracts.Queries.ExportAssignments;
using Relay.Core.Features.Assignments.Models;

namespace Relay.Core.Features.Assignments.Queries.ExportAssignments;

/// <summary>
/// The list as a file: the same filters and order as on screen, built on the server so it is
/// fast and opens the same in any spreadsheet. Values are typed (dates, numbers) so the sheet sorts
/// and filters properly.
/// </summary>
public class ExportAssignmentsHandler(
    IUnitOfWork unitOfWork,
    IPeopleDirectory directory,
    IExcelService excelService,
    IAssignmentVisibilityResolver visibility)
    : IRequestHandler<ExportAssignmentsQuery, FileStreamResult>
{
    /// <summary>A department's year is a few hundred top-level rows; this only stops a runaway request.</summary>
    public const int MaxRows = 10_000;

    public async Task<FileStreamResult> Handle(ExportAssignmentsQuery request, CancellationToken cancellationToken)
    {
        var filters = AssignmentGridFilters.From(request.Request.Filters);
        var context = await visibility.ForDepartmentAsync(filters.DepartmentId, cancellationToken);
        var assignments = await unitOfWork.AssignmentRepository.GetForExportAsync(
            filters, context, request.Request.IncludeSubAssignments, request.Request.Ids, MaxRows, cancellationToken);
        var visibleParentIds = await unitOfWork.AssignmentRepository.GetVisibleIdsAsync(
            assignments.Select(a => a.ParentId).OfType<int>().Distinct().ToList(), context, cancellationToken);

        var fileName = filters.Year is int year ? $"tasks_{year}" : "tasks_all_years";
        return await AssignmentExport.BuildAsync(assignments, visibleParentIds, directory, excelService, request.Request.Format, fileName);
    }
}
