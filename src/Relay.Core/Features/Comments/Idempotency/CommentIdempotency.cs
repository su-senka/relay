using System.Collections.Concurrent;

namespace Relay.Core.Features.Comments.Idempotency;

public sealed class CommentIdempotency : ICommentIdempotency
{
    // Per-process cache: it collapses double-submits against one instance, which is all the
    // single-node deployment needs. Scaling out requires moving this to a shared store.
    private static readonly TimeSpan ReplayWindow = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, Entry> _entries = new();

    public bool TryGetExistingCommentId(string idempotencyKey, int assignmentId, string authorGuid, out int commentId)
    {
        commentId = 0;

        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return false;

        var key = BuildKey(idempotencyKey, assignmentId, authorGuid);

        if (!_entries.TryGetValue(key, out var entry))
            return false;

        if (DateTimeOffset.UtcNow - entry.CreatedAtUtc > ReplayWindow)
        {
            _entries.TryRemove(key, out _);
            return false;
        }

        commentId = entry.CommentId;
        return true;
    }

    public void Store(string idempotencyKey, int assignmentId, string authorGuid, int commentId)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return;

        var key = BuildKey(idempotencyKey, assignmentId, authorGuid);
        _entries[key] = new Entry(commentId, DateTimeOffset.UtcNow);
    }

    private static string BuildKey(string idempotencyKey, int assignmentId, string authorGuid)
        => $"{assignmentId}:{authorGuid.Trim().ToUpperInvariant()}:{idempotencyKey.Trim()}";

    private sealed record Entry(int CommentId, DateTimeOffset CreatedAtUtc);
}
