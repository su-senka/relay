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

public sealed record AssignmentResponsibleChanged(int AssignmentId, Guid OldResponsible, Guid NewResponsible)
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

public sealed record PersonAssigned(int AssignmentId,
    Guid PersonGuid, Relationship Relationship, string? PersonName)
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

public sealed record AssignmentCreated(int AssignmentId, string Code, string Name)
    : AssignmentChangeEvent(AssignmentId)
{
    public override bool EmitsEditNotification => false;
}

public sealed record SubAssignmentCreated(int AssignmentId, string ChildCode, string ChildName)
    : AssignmentChangeEvent(AssignmentId)
{
    public override bool EmitsEditNotification => false;
}

public sealed record SubAssignmentCanceled(int AssignmentId, string ChildCode, string ChildName)
    : AssignmentChangeEvent(AssignmentId)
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
