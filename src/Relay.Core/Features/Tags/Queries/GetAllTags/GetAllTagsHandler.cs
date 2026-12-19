using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Features.Tags.Contracts;

namespace Relay.Core.Features.Tags.Queries.GetAllTags;

public class GetAllTagsHandler(ITagRepository tagRepository) : IRequestHandler<GetAllTagsQuery, IReadOnlyList<TagResponse>>
{
    public async Task<IReadOnlyList<TagResponse>> Handle(GetAllTagsQuery request, CancellationToken cancellationToken)
    {
        var entities = await tagRepository.GetAllTagsAsync();

        var tags = entities.Select(bo => new TagResponse
        {
            Id = bo.Id,
            Name = bo.Name.ToLower(),
        }).ToList();

        return tags;
    }
}
