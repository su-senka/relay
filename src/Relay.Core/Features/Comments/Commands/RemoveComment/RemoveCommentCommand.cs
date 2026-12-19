using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Comments.Commands.RemoveComment;

public record RemoveCommentCommand(int CommentId, string AuthorGuid) : IRequest<Nothing>;
