using Microsoft.AspNetCore.Mvc;
using Relay.Core.Contracts.Excel;
using Relay.Core.Contracts.People;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Contracts.Queries.ExportAssignments;

namespace Relay.Core.Features.Assignments.Queries.ExportAssignments;

/// <summary>
/// The one assignment table every list exports (Tasks, Personal view, Overdue), so a file
/// looks the same whichever page it came from. Values are typed (dates, numbers) so the sheet sorts
/// and filters properly.
/// </summary>
public static class AssignmentExport
{
    public static async Task<FileStreamResult> BuildAsync(
        IEnumerable<Assignment> assignments,
        IReadOnlySet<int> visibleParentIds,
        IPeopleDirectory directory,
        IExcelService excelService,
        ExportFormat format,
        string fileName)
    {
        var rows = new List<ExportRow>();
        foreach (var assignment in assignments)
            rows.Add(await ToRow(assignment, visibleParentIds, directory));

        return format == ExportFormat.Csv
            ? excelService.ExportCsv(rows, Columns, fileName + ".csv")
            : excelService.ExportTable(rows, Columns, fileName + ".xlsx");
    }

    private static readonly IReadOnlyList<ExcelColumn<ExportRow>> Columns =
    [
        new("Number", r => r.Code),
        new("Parent task", r => r.ParentCode),
        new("Name", r => r.Name),
        new("State", r => r.State),
        new("Solver", r => r.Solvers),
        new("Coworker", r => r.Coworkers),
        new("Category", r => r.Category),
        new("Sections", r => r.Sections),
        new("Started", r => r.Started),
        new("Deadline", r => r.Deadline),
        new("Progress %", r => r.PercentFinished),
    ];

    private static async Task<ExportRow> ToRow(Assignment a, IReadOnlySet<int> visibleParentIds, IPeopleDirectory directory)
    {
        var solvers = await NamesOf(a, Relationship.Solver, directory);
        var coworkers = await NamesOf(a, Relationship.Coworker, directory);

        return new ExportRow(
            Code: a.Code.SeparateCodeForView(),
            // A parent the reader cannot open stays unnamed (SEC-17).
            ParentCode: a.ParentId is int p && visibleParentIds.Contains(p) ? a.Parent?.Code.SeparateCodeForView() : null,
            Name: a.Name,
            State: StateLabel(a),
            Solvers: solvers,
            Coworkers: coworkers,
            Category: a.Category?.Name,
            Sections: string.Join("; ", a.Sections.Select(c => c.Name)),
            Started: a.DateStarted.Date,
            Deadline: a.DateOfExpectedCompletion.Date,
            PercentFinished: a.PercentFinished);
    }

    private static async Task<string> NamesOf(Assignment a, Relationship relationship, IPeopleDirectory directory)
    {
        var names = new List<string>();
        foreach (var person in a.AssignmentPeople.Where(p => p.Relationship == relationship))
        {
            var user = await directory.GetPersonAsync(person.PersonGuid);
            names.Add(user.DisplayName);
        }

        return string.Join("; ", names);
    }

    // Labels for one assignment, as the detail and chips name them (singular).
    private static string StateLabel(Assignment a) => a.State switch
    {
        State.Ongoing when a.DateOfExpectedCompletion <= DateTime.Now => "Overdue",
        State.Ongoing => "Ongoing",
        State.Completed => "Completed",
        State.Canceled when a.CanceledByAncestorId is not null => "Canceled with parent task",
        State.Canceled => "Canceled",
        State.InReview => "In review",
        _ => a.State.ToString(),
    };

    private sealed record ExportRow(
        string Code,
        string? ParentCode,
        string Name,
        string State,
        string Solvers,
        string Coworkers,
        string? Category,
        string Sections,
        DateTime Started,
        DateTime Deadline,
        int PercentFinished);
}
