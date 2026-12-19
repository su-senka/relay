using Relay.Core.Domain.Enums;
using Relay.Core.Features.Auditing;

namespace Relay.Core.Features.Notifications;

public sealed record AssignmentEditedNotification(
    int AssignmentId,
    Guid ActorGuid,
    DateTime OccurredAtUtc,
    bool Completed,
    IReadOnlyList<PersonRelationChange> AddedPeople,
    IReadOnlyList<PersonRelationChange> RemovedPeople,
    IReadOnlyList<string> ChangedFields,
    IReadOnlyList<AuditFieldChange>? Changes = null,
    string? Note = null,
    int CascadedCount = 0,
    bool CascadeCanceled = false,
    IReadOnlyList<Guid>? AddedByMention = null)
{
    public const string MessageType = "AssignmentEditedNotification";

    /// <summary>
    /// Whether anything is left to tell: edits merged into one can
    /// cancel out, a name changed and changed back.
    /// </summary>
    public bool HasContent => Completed || AddedPeople.Count > 0 || RemovedPeople.Count > 0
        || (Changes?.Count ?? 0) > 0 || !string.IsNullOrWhiteSpace(Note) || CascadedCount > 0;

    /// <summary>
    /// This notice and a later one by the same person on the same task, as one: each field from its first value to its last, dropped when it came back; people net
    /// of what was undone; the notes in order; cascades the same way summed, a cancel and a restore
    /// offset.
    /// </summary>
    public AssignmentEditedNotification MergeWith(AssignmentEditedNotification later)
    {
        // A member list (people in a role, sections) changes per member: Avery added and Pat added
        // are two changes, Avery added and removed none.
        var changes = new List<AuditFieldChange>();
        var byField = (Changes ?? []).Concat(later.Changes ?? [])
            .GroupBy(c => (c.Field, Member: AuditFieldKeys.IsMembership(c.Field) ? c.From ?? c.To : null));
        foreach (var field in byField)
        {
            var (first, last) = (field.First(), field.Last());
            if (first.From != last.To)
                changes.Add(new AuditFieldChange
                {
                    Field = field.Key.Field, From = first.From, FromLabel = first.FromLabel, To = last.To, ToLabel = last.ToLabel,
                });
        }

        // +1 an add, -1 a removal: what is left after both is the net change.
        var people = new Dictionary<PersonRelationChange, int>();
        foreach (var (list, sign) in new[] { (AddedPeople, 1), (RemovedPeople, -1), (later.AddedPeople, 1), (later.RemovedPeople, -1) })
            foreach (var p in list)
                people[p] = people.GetValueOrDefault(p) + sign;

        string?[] notes = [Note, later.Note];
        var note = string.Join("\n\n", notes.Where(n => !string.IsNullOrWhiteSpace(n)));

        // Signed: + canceled with this task, - restored with it.
        var cascade = (CascadeCanceled ? CascadedCount : -CascadedCount)
            + (later.CascadeCanceled ? later.CascadedCount : -later.CascadedCount);

        var addedPeople = people.Where(p => p.Value > 0).Select(p => p.Key).ToList();

        return this with
        {
            Completed = Completed || later.Completed,
            AddedPeople = addedPeople,
            // Still added after both: someone added by a mention and removed again is no longer here.
            AddedByMention = (AddedByMention ?? []).Union(later.AddedByMention ?? [])
                .Where(g => addedPeople.Any(p => p.PersonGuid == g)).ToList(),
            RemovedPeople = people.Where(p => p.Value < 0).Select(p => p.Key).ToList(),
            ChangedFields = ChangedFields.Union(later.ChangedFields).ToList(),
            Changes = changes,
            Note = note.Length == 0 ? null : note,
            CascadedCount = Math.Abs(cascade),
            CascadeCanceled = cascade > 0,
        };
    }
}

public sealed record PersonRelationChange(Guid PersonGuid, Relationship Relationship);

public interface IAssignmentEditedNotifier
{
    Task NotifyAsync(AssignmentEditedNotification notification, CancellationToken cancellationToken = default);
}
