using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Models;
using Relay.Core.Features.Sections.Mapping;
using Relay.Core.Features.Sections.Models;
using Relay.Core.Features.Sections.Contracts.Commands.GetSectionStatistics;

namespace Relay.Core.Features.Sections.Queries.GetSectionStatistics;

public class GetSectionStatisticsQuery(GetSectionStatisticsRequest request) : IRequest<GetSectionStatisticsResponse>
{
    public GetSectionStatisticsRequest Request { get; } = request;
}

public class GetSectionStatisticsHandler(IUnitOfWork unitOfWork, ISectionsMapper sectionsMapper) : IRequestHandler<GetSectionStatisticsQuery, GetSectionStatisticsResponse>
{
    public async Task<GetSectionStatisticsResponse> Handle(GetSectionStatisticsQuery request, CancellationToken cancellationToken)
    {
        var requestBo = new GetSectionStatisticsRequestBo
        {
            Year = request.Request.Year,
            DepartmentId = request.Request.DepartmentId,
            SectionIds = request.Request.SectionIds,
            ReturnAllSections = request.Request.ReturnAllSections
        };

        var repoFilter = ToGetSectionStatisticsFilter(requestBo);

        var sectionStatistics = await unitOfWork.SectionsRepository.GetSectionStatisticsAsync(repoFilter);

        var dto = MapSectionStatistics(sectionStatistics);

        return new GetSectionStatisticsResponse
        {
            SectionList = dto.Sections.Select(c => new GetSectionStatisticsSectionResponse
            {
                Id = c.Id,
                Name = c.Name,
                TotalAssignments = c.TotalAssignments,
                TotalCompletedCount = c.TotalCompletedCount,
                TotalLateCount = c.TotalLateCount
            }).ToList()
        };
    }

    private static GetSectionStatisticsFilter ToGetSectionStatisticsFilter(GetSectionStatisticsRequestBo bo)
    {
        return new GetSectionStatisticsFilter
        {
            Year = bo.Year,
            DepartmentId = bo.DepartmentId,
            SectionIds = bo.SectionIds,
            ReturnAllSections = bo.ReturnAllSections
        };
    }

    private SectionStatistics MapSectionStatistics(IEnumerable<Section> sectionStatistics)
    {
        var sectionStatisticsBo = sectionStatistics.Select(sectionsMapper.MapSectionToSectionBoIncludeStats);

        var summaryBo = new SectionStatistics
        {
            Sections = sectionStatisticsBo
        };

        return summaryBo;
    }
}
