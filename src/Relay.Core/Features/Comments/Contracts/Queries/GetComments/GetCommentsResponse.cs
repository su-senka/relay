namespace Relay.Core.Features.Comments.Contracts.Queries.GetComments;

public record GetCommentsResponse
{
    public required IReadOnlyList<CommentResponse> Comments { get; init; }
}
