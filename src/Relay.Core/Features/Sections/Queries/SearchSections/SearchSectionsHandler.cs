using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Sections.Mapping;
using Relay.Core.Features.Sections.Contracts;
using Relay.Core.Features.Sections.Contracts.Queries.SearchSections;

namespace Relay.Core.Features.Sections.Queries.SearchSections;

public class SearchSectionsQuery(string searchString, int departmentId, int maxResults = 5) : IRequest<SearchSectionsResponse>
{
    public string SearchString { get; } = searchString;
    public int DepartmentId { get; } = departmentId;
    public int MaxResults { get; } = maxResults;
}

public class SearchSectionsHandler(IUnitOfWork unitOfWork, ISectionsMapper sectionsMapper) : IRequestHandler<SearchSectionsQuery, SearchSectionsResponse>
{
    public async Task<SearchSectionsResponse> Handle(SearchSectionsQuery request, CancellationToken cancellationToken)
    {
        var entities = await unitOfWork.SectionsRepository.GetSectionsBySearchStringAsync(request.SearchString, request.DepartmentId, request.MaxResults, cancellationToken);
        var sectionsBOs = entities.Select(sectionsMapper.MapSectionToSectionBo).OrderBy(section => section.Name).ToList();

        var sections = sectionsBOs.Select(bo => new SectionResponse
        {
            Id = bo.Id,
            Name = bo.Name,
            TotalAssignments = bo.TotalAssignments,
            TotalCompletedCount = bo.TotalCompletedCount,
            TotalLateCount = bo.TotalLateCount
        }).ToList();

        return new SearchSectionsResponse { Sections = sections };
    }
}
