using Relay.Core.Common.Messaging;
using Relay.Core.Features.Comments.Contracts.Commands.AddComment;

namespace Relay.Core.Features.Comments.Commands.AddComment;

public record AddCommentCommand(
    int AssignmentId,
    string Text,
    string AuthorGuid,
    string? IdempotencyKey = null) : IRequest<AddCommentResponse>;
