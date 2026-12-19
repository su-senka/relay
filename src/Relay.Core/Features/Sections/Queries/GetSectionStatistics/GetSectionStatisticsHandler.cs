using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Sections.Models;
using Relay.Core.Features.Sections.Contracts.Commands.GetSectionStatistics;

namespace Relay.Core.Features.Sections.Queries.GetSectionStatistics;

public class GetSectionStatisticsQuery(GetSectionStatisticsRequest request) : IRequest<GetSectionStatisticsResponse>
{
    public GetSectionStatisticsRequest Request { get; } = request;
}

/// <summary>
/// The dashboard's section cards. Counts follow the Tasks list exactly (visibility,
/// every level, the shared overdue rule), so each number equals the segment it links to.
/// </summary>
public class GetSectionStatisticsHandler(IUnitOfWork unitOfWork, IAssignmentVisibilityResolver visibility)
    : IRequestHandler<GetSectionStatisticsQuery, GetSectionStatisticsResponse>
{
    public async Task<GetSectionStatisticsResponse> Handle(GetSectionStatisticsQuery request, CancellationToken cancellationToken)
    {
        var filter = new GetSectionStatisticsFilter
        {
            Year = request.Request.Year,
            DepartmentId = request.Request.DepartmentId,
            SectionIds = request.Request.SectionIds,
            ReturnAllSections = request.Request.ReturnAllSections
        };

        var sections = await unitOfWork.SectionsRepository.GetSectionStatisticsAsync(filter);
        var context = await visibility.ForDepartmentAsync(filter.DepartmentId, cancellationToken);
        var counts = await unitOfWork.AssignmentRepository.GetSectionStateCountsAsync(
            filter.DepartmentId, filter.Year, context, cancellationToken);

        return new GetSectionStatisticsResponse
        {
            SectionList = sections.Select(c =>
            {
                var n = counts.GetValueOrDefault(c.Id);
                return new GetSectionStatisticsSectionResponse
                {
                    Id = c.Id,
                    Name = c.Name,
                    TotalAssignments = n?.Total ?? 0,
                    TotalCompletedCount = n?.Completed ?? 0,
                    TotalLateCount = n?.Overdue ?? 0,
                    TotalCanceledCount = n?.Canceled ?? 0,
                };
            }).ToList()
        };
    }
}
