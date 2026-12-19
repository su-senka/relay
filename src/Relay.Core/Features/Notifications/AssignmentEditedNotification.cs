using Relay.Core.Domain.Enums;

namespace Relay.Core.Features.Notifications;

public sealed record AssignmentEditedNotification(
    int AssignmentId,
    Guid ActorGuid,
    DateTime OccurredAtUtc,
    bool Completed,
    IReadOnlyList<PersonRelationChange> AddedPeople,
    IReadOnlyList<PersonRelationChange> RemovedPeople,
    IReadOnlyList<string> ChangedFields)
{
    public const string MessageType = "AssignmentEditedNotification";
}

public sealed record PersonRelationChange(Guid PersonGuid, Relationship Relationship);

public interface IAssignmentEditedNotifier
{
    Task NotifyAsync(AssignmentEditedNotification notification, CancellationToken cancellationToken = default);
}
