using Relay.Core.Features.Teams;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Contracts.Excel;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Contracts.Queries.ExportAssignments;
using Relay.Core.Features.Assignments.Queries.ListPersonalAssignments;

namespace Relay.Core.Features.Assignments.Queries.ExportAssignments;

public record ExportPersonalAssignmentsQuery(ExportPersonalAssignmentsRequest Request) : IRequest<FileStreamResult>, ITeamFiltered
{
    int? ITeamFiltered.FilterTeamId => Request.Filters.TeamId;
}

/// <summary>"Personal view" as a file: the caller's own assignments with the page's filters and order.</summary>
public class ExportPersonalAssignmentsHandler(IUnitOfWork unitOfWork, IPeopleDirectory directory, IExcelService excelService,
    IAssignmentVisibilityResolver visibility)
    : IRequestHandler<ExportPersonalAssignmentsQuery, FileStreamResult>
{
    public async Task<FileStreamResult> Handle(ExportPersonalAssignmentsQuery request, CancellationToken cancellationToken)
    {
        var filters = ListPersonalAssignmentsHandler.ToPersonalAssignmentsFilter(request.Request.Filters);
        filters.Skip = 0;
        filters.Take = ExportAssignmentsHandler.MaxRows;

        var context = await visibility.ForCallerAsync(cancellationToken);
        var result = await unitOfWork.AssignmentRepository.GetPersonalAssignments(filters, context);
        var ids = request.Request.Ids;
        var rows = ids is { Count: > 0 } ? result.Items.Where(a => ids.Contains(a.Id)) : result.Items;

        var rowList = rows.ToList();
        var visibleParentIds = await unitOfWork.AssignmentRepository.GetVisibleIdsAsync(
            rowList.Select(a => a.ParentId).OfType<int>().Distinct().ToList(), context, cancellationToken);

        return await AssignmentExport.BuildAsync(rowList, visibleParentIds, directory, excelService, request.Request.Format, $"my_tasks_{filters.YearFilter}");
    }
}
