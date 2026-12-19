namespace Relay.Core.Features.Comments.Contracts.Commands.AddComment;

public record AddCommentResponse
{
    public required int Id { get; init; }
    public required bool Created { get; init; }
}
