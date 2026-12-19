using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Features.Comments.Contracts.Commands.AddComment;

public record AddCommentRequest
{
    public required int AssignmentId { get; init; }

    [Required]
    public required string Text { get; init; }

    [Required]
    public required string AuthorGuid { get; init; }
}
