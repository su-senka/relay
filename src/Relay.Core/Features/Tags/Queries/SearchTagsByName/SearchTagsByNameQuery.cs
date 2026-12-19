using Relay.Core.Common.Messaging;
using Relay.Core.Features.Tags.Contracts;

namespace Relay.Core.Features.Tags.Queries.SearchTagsByName;

public record SearchTagsByNameQuery(string Name) : IRequest<IReadOnlyList<TagResponse>>;
