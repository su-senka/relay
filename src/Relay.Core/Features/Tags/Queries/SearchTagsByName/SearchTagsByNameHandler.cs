using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Features.Tags.Contracts;

namespace Relay.Core.Features.Tags.Queries.SearchTagsByName;

public class SearchTagsByNameHandler(ITagRepository tagRepository) : IRequestHandler<SearchTagsByNameQuery, IReadOnlyList<TagResponse>>
{
    public async Task<IReadOnlyList<TagResponse>> Handle(SearchTagsByNameQuery request, CancellationToken cancellationToken)
    {
        var entities = await tagRepository.GetTagsByNameAsync(request.Name);

        var tags = entities.Select(bo => new TagResponse
        {
            Id = bo.Id,
            Name = bo.Name.ToLower(),
        }).ToList();

        return tags;
    }
}
