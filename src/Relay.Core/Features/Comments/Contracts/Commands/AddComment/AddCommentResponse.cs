namespace Relay.Core.Features.Comments.Contracts.Commands.AddComment;

public record AddCommentResponse
{
    public required int Id { get; init; }
    public required bool Created { get; init; }

    /// <summary>People the comment added as Informed by mentioning them, for the toast.</summary>
    public IReadOnlyList<string> AddedInformed { get; init; } = [];
}
