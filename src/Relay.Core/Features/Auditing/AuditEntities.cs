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
    public const string Attachment = "Attachment";

    public static string ForRelationship(Relationship relationship) => relationship switch
    {
        Relationship.Coworker => "Coworking",
        _ => relationship.ToString(),
    };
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
    SubAssignmentCanceled = 19,
    NoteAdded = 20,
    SubmittedForReview = 21,
    ReviewRejected = 22,
    ResponsibleChanged = 23,
    Shared = 24,
    Unshared = 25,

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
}
