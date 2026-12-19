using Relay.Core.Common.Messaging;
using Relay.Core.Features.Comments.Contracts;

namespace Relay.Core.Features.Comments.Queries.GetComments;

public record GetCommentsQuery(int AssignmentId) : IRequest<IReadOnlyList<CommentResponse>>;
