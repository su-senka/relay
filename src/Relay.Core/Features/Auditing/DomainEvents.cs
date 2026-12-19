using Relay.Core.Domain.Enums;

namespace Relay.Core.Features.Auditing;

public interface IDomainEvent
{
    Guid ActorGuid { get; set; }
    DateTime OccurredAtUtc { get; set; }
}

public interface IHasDomainEvents
{
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }
    void Raise(IDomainEvent domainEvent);
    void ClearDomainEvents();
}

/// <summary>
/// An event raised on another assignment as a consequence of the change a person made: a
/// sub-task's change on its parent, a cascade on a descendant. The edit's note belongs to the
/// change itself, never to one of these.
/// </summary>
public interface IFollowOnEvent;

public abstract record AssignmentChangeEvent(int AssignmentId) : IDomainEvent
{
    public Guid ActorGuid { get; set; }
    public DateTime OccurredAtUtc { get; set; }

    public virtual bool EmitsEditNotification => true;
}

public sealed record AssignmentRenamed(int AssignmentId, string OldName, string NewName)
    : AssignmentChangeEvent(AssignmentId);

public sealed record AssignmentDescriptionChanged(int AssignmentId, string OldDescription, string NewDescription)
    : AssignmentChangeEvent(AssignmentId);

public sealed record AssignmentProgressChanged(int AssignmentId, int OldPercent, int NewPercent, bool IsSystemGenerated)
    : AssignmentChangeEvent(AssignmentId)
{
    public override bool EmitsEditNotification => !IsSystemGenerated;
}

public sealed record AssignmentStateChanged(int AssignmentId, State OldState, State NewState, bool IsSystemGenerated)
    : AssignmentChangeEvent(AssignmentId)
{
    public override bool EmitsEditNotification => !IsSystemGenerated;
}

public sealed record AssignmentDatesChanged(int AssignmentId,
    DateTime? OldStarted, DateTime? NewStarted, DateTime? OldExpected, DateTime? NewExpected)
    : AssignmentChangeEvent(AssignmentId);

public sealed record AssignmentCategoryChanged(int AssignmentId,
    int? OldCategoryId, string? OldCategoryName, int? NewCategoryId, string? NewCategoryName)
    : AssignmentChangeEvent(AssignmentId);

/// <summary>The position holder of a top-level assignment changed; labels are "ABBR – Position".</summary>
public sealed record AssignmentPositionChanged(int AssignmentId,
    int? OldFunctionId, string? OldLabel, int? NewFunctionId, string? NewLabel)
    : AssignmentChangeEvent(AssignmentId);

/// <summary>The names are a snapshot from AD at the change, so history keeps them (null: not resolved).</summary>
public sealed record AssignmentResponsibleChanged(int AssignmentId, Guid OldResponsible, Guid NewResponsible,
    string? OldName = null, string? NewName = null)
    : AssignmentChangeEvent(AssignmentId);

public sealed record AssignmentTagsChanged(int AssignmentId,
    IReadOnlyList<string> OldTagNames, IReadOnlyList<string> NewTagNames)
    : AssignmentChangeEvent(AssignmentId);

public sealed record AssignmentNoteAdded(int AssignmentId)
    : AssignmentChangeEvent(AssignmentId);

public sealed record AssignmentSubmittedForReview(int AssignmentId)
    : AssignmentChangeEvent(AssignmentId)
{
    public override bool EmitsEditNotification => false;
}

public sealed record AssignmentReviewRejected(int AssignmentId)
    : AssignmentChangeEvent(AssignmentId)
{
    public override bool EmitsEditNotification => false;
}

/// <param name="ByMention">Added as Informed because the text mentioned them.</param>
public sealed record PersonAssigned(int AssignmentId,
    Guid PersonGuid, Relationship Relationship, string? PersonName, bool ByMention = false)
    : AssignmentChangeEvent(AssignmentId);

public sealed record PersonUnassigned(int AssignmentId,
    Guid PersonGuid, Relationship Relationship, string? PersonName)
    : AssignmentChangeEvent(AssignmentId);

public sealed record SectionAttached(int AssignmentId, int SectionId, string SectionName)
    : AssignmentChangeEvent(AssignmentId);

public sealed record SectionDetached(int AssignmentId, int SectionId, string SectionName)
    : AssignmentChangeEvent(AssignmentId);

public sealed record AssignmentShared(int AssignmentId, int DepartmentId, string? DepartmentName)
    : AssignmentChangeEvent(AssignmentId)
{
    public override bool EmitsEditNotification => false;
}

public sealed record AssignmentUnshared(int AssignmentId, int DepartmentId, string? DepartmentName)
    : AssignmentChangeEvent(AssignmentId)
{
    public override bool EmitsEditNotification => false;
}

public sealed record AssignmentLocked(int AssignmentId, Guid LockedByGuid, DateTime LockedAtUtc)
    : AssignmentChangeEvent(AssignmentId)
{
    public override bool EmitsEditNotification => false;
}

public sealed record AssignmentUnlocked(
    int AssignmentId,
    Guid UnlockedByGuid,
    DateTime UnlockedAtUtc,
    DateTime PreviouslyLockedAtUtc)
    : AssignmentChangeEvent(AssignmentId)
{
    public override bool EmitsEditNotification => false;
}

public sealed record AssignmentCreated(int AssignmentId, string Code, string Name)
    : AssignmentChangeEvent(AssignmentId)
{
    public override bool EmitsEditNotification => false;
}

/// <summary>
/// Moved in from the previous year under another number than it had there, because that one was
/// taken: "Carried over from 26 013 as 27 045".
/// </summary>
public sealed record AssignmentTransferredIn(int AssignmentId, string OriginCode, string Code)
    : AssignmentChangeEvent(AssignmentId)
{
    public override bool EmitsEditNotification => false;
}

public sealed record SubAssignmentCreated(int AssignmentId, string ChildCode, string ChildName)
    : AssignmentChangeEvent(AssignmentId), IFollowOnEvent
{
    public override bool EmitsEditNotification => false;
}

/// <summary>
/// What happened to a sub-task, recorded on its parent (<paramref name="AssignmentId"/>) with the
/// child's code and name. None of them mails anyone: the
/// child's own change already does.
/// </summary>
public sealed record SubAssignmentDeleted(int AssignmentId, string ChildCode, string ChildName)
    : AssignmentChangeEvent(AssignmentId), IFollowOnEvent
{
    public override bool EmitsEditNotification => false;
}

/// <inheritdoc cref="SubAssignmentDeleted"/>
public sealed record SubAssignmentCompleted(int AssignmentId, string ChildCode, string ChildName)
    : AssignmentChangeEvent(AssignmentId), IFollowOnEvent
{
    public override bool EmitsEditNotification => false;
}

/// <inheritdoc cref="SubAssignmentDeleted"/>
public sealed record SubAssignmentCanceled(int AssignmentId, string ChildCode, string ChildName)
    : AssignmentChangeEvent(AssignmentId), IFollowOnEvent
{
    public override bool EmitsEditNotification => false;
}

/// <inheritdoc cref="SubAssignmentDeleted"/>
public sealed record SubAssignmentReopened(int AssignmentId, string ChildCode, string ChildName)
    : AssignmentChangeEvent(AssignmentId), IFollowOnEvent
{
    public override bool EmitsEditNotification => false;
}

/// <summary>
/// An open descendant canceled because its ancestor <paramref name="AncestorId"/> was:
/// "Canceled with parent task". <paramref name="OldState"/> is what reopening the ancestor restores.
/// </summary>
public sealed record AssignmentCanceledByAncestor(
    int AssignmentId, State OldState, int AncestorId, string AncestorCode, string AncestorName)
    : AssignmentChangeEvent(AssignmentId), IFollowOnEvent
{
    public override bool EmitsEditNotification => false;
}

/// <summary>A descendant the cascade canceled, back in <paramref name="NewState"/> as its ancestor reopens.</summary>
public sealed record AssignmentRestoredWithAncestor(
    int AssignmentId, State NewState, int AncestorId, string AncestorCode, string AncestorName)
    : AssignmentChangeEvent(AssignmentId), IFollowOnEvent
{
    public override bool EmitsEditNotification => false;
}

public sealed record AttachmentAdded(int AssignmentId, string FileName)
    : AssignmentChangeEvent(AssignmentId)
{
    public override bool EmitsEditNotification => false;
}

public sealed record AttachmentRemoved(int AssignmentId, string FileName)
    : AssignmentChangeEvent(AssignmentId)
{
    public override bool EmitsEditNotification => false;
}

/// <summary>A super-admin brought a deleted attachment back.</summary>
public sealed record AttachmentRestored(int AssignmentId, string FileName)
    : AssignmentChangeEvent(AssignmentId)
{
    public override bool EmitsEditNotification => false;
}

/// <summary>
/// "Related to" added, raised on each of the two tasks with the other
/// one's code and name. <paramref name="IsSystemGenerated"/>: carried over by a year transfer.
/// Nobody is mailed.
/// </summary>
public sealed record AssignmentLinked(int AssignmentId, int OtherId, string OtherCode, string OtherName,
    bool IsSystemGenerated = false)
    : AssignmentChangeEvent(AssignmentId)
{
    public override bool EmitsEditNotification => false;
}

/// <inheritdoc cref="AssignmentLinked"/>
public sealed record AssignmentUnlinked(int AssignmentId, int OtherId, string OtherCode, string OtherName)
    : AssignmentChangeEvent(AssignmentId)
{
    public override bool EmitsEditNotification => false;
}
