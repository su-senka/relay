using Relay.Core.Common.Messaging;
using Relay.Core.Features.Tags.Contracts;

namespace Relay.Core.Features.Tags.Queries.GetAllTags;

public record GetAllTagsQuery : IRequest<IReadOnlyList<TagResponse>>;
