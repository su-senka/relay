namespace Relay.Core.Features.Notifications;

/// <summary>
/// The cancel or reopen of <paramref name="AncestorId"/> carried <paramref name="AssignmentIds"/>
/// along. People on the ancestor learn of it from its own
/// change notice; everyone else on those tasks gets one notice listing the ones they are in.
/// </summary>
public sealed record AssignmentCascadeNotification(
    int AncestorId, Guid ActorGuid, bool Canceled, IReadOnlyList<int> AssignmentIds, string? Note = null)
{
    public const string MessageType = "AssignmentCascadeNotification";
}
