using System.ComponentModel.DataAnnotations.Schema;
using Relay.Core.Domain.Enums;

namespace Relay.Core.Features.Auditing;

public interface ICurrentUserAccessor
{
    Guid? UserId { get; }
}

public static class CurrentUserAccessorExtensions
{
    public static Guid GetActor(this ICurrentUserAccessor currentUser, Guid? requestAuthor = null)
        => currentUser.UserId ?? requestAuthor ?? Guid.Empty;
}

public static class AuditFieldKeys
{
    public const string Name = "Name";
    public const string Description = "Description";
    public const string PercentFinished = "PercentFinished";
    public const string State = "State";
    public const string DateStarted = "DateStarted";
    public const string DateOfExpectedCompletion = "DateOfExpectedCompletion";
    public const string Category = "Category";
    public const string Owner = "Owner";
    public const string Responsible = "Responsible";
    public const string Tags = "Tags";
    public const string Section = "Section";
    public const string Department = "Department";
    public const string Code = "Code";
    public const string SubAssignment = "SubAssignment";
    /// <summary>The ancestor whose cancel or reopen carried this one along.</summary>
    public const string Ancestor = "Ancestor";
    public const string Attachment = "Attachment";
    public const string Lock = "Lock";
    /// <summary>"Related to": the other task's id, its code and name as the label.</summary>
    public const string Link = "Link";

    public static string ForRelationship(Relationship relationship) => relationship switch
    {
        Relationship.Coworker => "Coworking",
        _ => relationship.ToString(),
    };

    /// <summary>
    /// Fields that list members, one change per member coming or going (the other side empty);
    /// the rest hold one value.
    /// </summary>
    public static bool IsMembership(string field)
        => field is "Coworking" or nameof(Relationship.Solver) or nameof(Relationship.Informed) or Section or Department;
}

public interface IAuditable
{
    Guid? LastModifiedByGuid { get; set; }
    DateTime LastModifiedAtUtc { get; set; }
}

public enum AssignmentChangeKind
{
    Created = 0,
    Renamed = 1,
    DescriptionChanged = 2,
    ProgressChanged = 3,
    StateChanged = 4,
    Completed = 5,
    Reopened = 6,
    Canceled = 7,
    DatesChanged = 8,
    CategoryChanged = 9,
    OwnerChanged = 10,
    TagsChanged = 11,
    PersonAssigned = 12,
    PersonUnassigned = 13,
    SectionAttached = 14,
    SectionDetached = 15,
    AttachmentAdded = 16,
    AttachmentRemoved = 17,
    SubAssignmentCreated = 18,
    // Raised on delete since the start, under the name SubAssignmentCanceled; stored rows of 19 are
    // deletes, so the name now says so.
    SubAssignmentDeleted = 19,
    NoteAdded = 20,
    SubmittedForReview = 21,
    ReviewRejected = 22,
    ResponsibleChanged = 23,
    Shared = 24,
    Unshared = 25,
    Locked = 26,
    Unlocked = 27,
    SubAssignmentCompleted = 28,
    SubAssignmentCanceled = 29,
    SubAssignmentReopened = 30,
    CanceledByAncestor = 31,
    RestoredWithAncestor = 32,
    /// <summary>Moved in from the previous year under a new number (<see cref="AssignmentTransferredIn"/>).</summary>
    TransferredIn = 33,
    /// <summary>"Related to" added or removed; written on both tasks.</summary>
    LinkAdded = 34,
    LinkRemoved = 35,
    /// <summary>A deleted attachment restored by a super-admin.</summary>
    AttachmentRestored = 36,

    Edited = 100,
}

public sealed class AssignmentChangeLogEntry
{
    public long Id { get; set; }

    public int AssignmentId { get; set; }

    public Guid CorrelationId { get; set; }

    public Guid ActorGuid { get; set; }
    public DateTime OccurredAtUtc { get; set; }

    public AssignmentChangeKind Kind { get; set; }

    public bool IsSystemGenerated { get; set; }

    public string? Note { get; set; }

    public List<AuditFieldChange> Fields { get; set; } = [];
}

public sealed class AuditFieldChange
{
    public required string Field { get; set; }
    public string? From { get; set; }
    public string? To { get; set; }

    public string? FromLabel { get; set; }
    public string? ToLabel { get; set; }
}

public sealed class OutboxMessage
{
    public long Id { get; set; }
    public Guid CorrelationId { get; set; }
    public DateTime OccurredAtUtc { get; set; }

    public required string Type { get; set; }

    public required string Payload { get; set; }

    public DateTime? ProcessedAtUtc { get; set; }
    public int Attempts { get; set; }
    public string? Error { get; set; }

    /// <summary>Not sent before this: a pending notice that further quick edits merge into.</summary>
    public DateTime? NotBeforeUtc { get; set; }

    /// <summary>What may merge into this message while it waits (<c>edit:{assignment}:{actor}</c>).</summary>
    public string? CoalesceKey { get; set; }
}
