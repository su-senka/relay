using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Features.Comments.Contracts.Commands.RemoveComment;

public record RemoveCommentRequest
{
    public required int CommentId { get; init; }

    [Required]
    public required string AuthorGuid { get; init; }
}
