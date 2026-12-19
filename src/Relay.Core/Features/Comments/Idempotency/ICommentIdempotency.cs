namespace Relay.Core.Features.Comments.Idempotency;

public interface ICommentIdempotency
{
    bool TryGetExistingCommentId(string idempotencyKey, int assignmentId, string authorGuid, out int commentId);

    void Store(string idempotencyKey, int assignmentId, string authorGuid, int commentId);
}
