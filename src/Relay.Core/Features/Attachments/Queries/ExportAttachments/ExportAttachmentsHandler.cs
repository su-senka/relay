using FluentValidation;
using FluentValidation.Results;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Contracts.Excel;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Contracts.Queries.ExportAssignments;
using Relay.Core.Features.Assignments.Helpers;
using Relay.Core.Features.Assignments.Queries.ExportAssignments;
using Relay.Core.Features.Attachments.Queries.GetPagedAttachments;

namespace Relay.Core.Features.Attachments.Queries.ExportAttachments;

public class ExportAttachmentsHandler(IUnitOfWork unitOfWork, IPeopleDirectory directory, IExcelService excelService)
    : IRequestHandler<ExportAttachmentsQuery, FileStreamResult>
{
    public const string TooManyRows = "Too many rows, narrow the filter.";

    public async Task<FileStreamResult> Handle(ExportAttachmentsQuery request, CancellationToken cancellationToken)
    {
        var filters = GetPagedAttachmentsHandler.ToAttachmentGridFilters(request.Filters);
        var max = ExportAssignmentsHandler.MaxRows;

        // One more than the cap tells an overflow from an exact fit.
        var attachments = await unitOfWork.AttachmentsRepository.GetForExportAsync(filters, max + 1, cancellationToken);
        if (attachments.Count > max)
            throw new ValidationException([new ValidationFailure(nameof(request.Filters), TooManyRows)]);

        var authors = await AssignmentBaseDataMap.FetchAdUsersAsync(directory, attachments.Select(a => a.AuthorGuid));
        var rows = attachments.Select(a => new Row(
            Code: a.Assignment.Code.SeparateCodeForView(),
            Name: a.Assignment.Name,
            Department: a.Assignment.PrimaryDepartment.DepartmentName,
            Shared: filters.DepartmentId is { } u && a.Assignment.PrimaryDepartmentId != u ? "Ano" : "Ne",
            File: a.Name,
            Size: a.SizeBytes,
            Author: authors[a.AuthorGuid].DisplayName,
            Added: a.DateInserted,
            Modified: a.DateModified,
            State: a.IsHidden ? "Deleted" : "Active",
            Locked: a.Assignment.IsLocked ? "Ano" : "Ne")).ToList();

        var departmentPart = filters.DepartmentId is { } departmentId
            ? (await unitOfWork.DepartmentRepository.GetByIdAsync(departmentId)).Code.ToString()
            : "all";
        var fileName = $"attachments_{departmentPart}_{filters.Year}";

        return request.Format == ExportFormat.Csv
            ? excelService.ExportCsv(rows, Columns, fileName + ".csv")
            : excelService.ExportTable(rows, Columns, fileName + ".xlsx");
    }

    private static readonly IReadOnlyList<ExcelColumn<Row>> Columns =
    [
        new("Task number", r => r.Code),
        new("Task name", r => r.Name),
        new("Department (primary)", r => r.Department),
        new("Shared", r => r.Shared),
        new("File", r => r.File),
        new("Size (B)", r => r.Size),
        new("Uploaded by", r => r.Author),
        new("Uploaded", r => r.Added),
        new("Modified", r => r.Modified),
        new("State", r => r.State),
        new("Locked", r => r.Locked),
    ];

    private sealed record Row(
        string Code, string Name, string Department, string Shared, string File, long? Size,
        string Author, DateTime Added, DateTime? Modified, string State, string Locked);
}
