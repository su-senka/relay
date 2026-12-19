using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Sections.Mapping;
using Relay.Core.Features.Sections.Contracts;
using Relay.Core.Features.Sections.Contracts.Queries.GetAllSections;

namespace Relay.Core.Features.Sections.Queries.GetAllSections;

public class GetAllSectionsQuery(int departmentId) : IRequest<GetAllSectionsResponse>
{
    public int DepartmentId { get; } = departmentId;
}

public class GetAllSectionsHandler(IUnitOfWork unitOfWork, ISectionsMapper sectionsMapper) : IRequestHandler<GetAllSectionsQuery, GetAllSectionsResponse>
{
    public async Task<GetAllSectionsResponse> Handle(GetAllSectionsQuery request, CancellationToken cancellationToken)
    {
        var entities = await unitOfWork.SectionsRepository.GetDepartmentsSectionsAsync(request.DepartmentId);
        var sectionsBOs = entities.Select(sectionsMapper.MapSectionToSectionBoIncludeStats).OrderBy(sections => sections.Name).ToList();

        var sections = sectionsBOs.Select(bo => new SectionResponse
        {
            Id = bo.Id,
            Name = bo.Name,
            TotalAssignments = bo.TotalAssignments,
            TotalCompletedCount = bo.TotalCompletedCount,
            TotalLateCount = bo.TotalLateCount
        }).ToList();

        return new GetAllSectionsResponse { Sections = sections };
    }
}
