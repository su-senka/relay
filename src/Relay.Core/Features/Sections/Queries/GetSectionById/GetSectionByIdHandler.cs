using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Sections.Mapping;
using Relay.Core.Features.Sections.Contracts;
using Relay.Core.Features.Sections.Contracts.Queries.GetSectionById;

namespace Relay.Core.Features.Sections.Queries.GetSectionById;

public class GetSectionByIdQuery(int id) : IRequest<GetSectionByIdResponse>
{
    public int Id { get; } = id;
}

public class GetSectionByIdHandler(IUnitOfWork unitOfWork, ISectionsMapper sectionsMapper) : IRequestHandler<GetSectionByIdQuery, GetSectionByIdResponse>
{
    public async Task<GetSectionByIdResponse> Handle(GetSectionByIdQuery request, CancellationToken cancellationToken)
    {
        var entity = await unitOfWork.SectionsRepository.GetByIdAsync(request.Id);
        var sectionBo = sectionsMapper.MapSectionToSectionBo(entity);

        var section = new SectionResponse
        {
            Id = sectionBo.Id,
            Name = sectionBo.Name,
            TotalAssignments = sectionBo.TotalAssignments,
            TotalCompletedCount = sectionBo.TotalCompletedCount,
            TotalLateCount = sectionBo.TotalLateCount
        };

        return new GetSectionByIdResponse { Section = section };
    }
}
