namespace Relay.Core.Features.Comments.Contracts;

public record CommentPersonResponse
{
    public required string DisplayName { get; init; }
    public required string GUID { get; init; }
    public required string Username { get; init; }
    public required string Email { get; init; }
}

public record CommentResponse
{
    public required int Id { get; init; }

    public required int AssignmentId { get; init; }

    public required string Text { get; init; }

    public required DateTime DateCreated { get; init; }

    public required CommentPersonResponse Author { get; init; }
}
