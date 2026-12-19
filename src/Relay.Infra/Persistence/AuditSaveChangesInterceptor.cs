using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Notifications;

namespace Relay.Infra.Persistence;

public sealed class AuditSaveChangesInterceptor(ICurrentUserAccessor currentUser, IAuditContext auditContext) : SaveChangesInterceptor
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var context = eventData.Context;
        if (context is not null)
            Audit(context);

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
            Audit(eventData.Context);

        return base.SavingChanges(eventData, result);
    }

    private void Audit(DbContext context)
    {
        var nowUtc = DateTime.UtcNow;
        var actor = currentUser.UserId ?? Guid.Empty;

        StampAuditColumns(context, nowUtc, actor);

        var correlationId = Guid.NewGuid();

        var events = DrainDomainEvents(context);
        events.AddRange(auditContext.DrainEvents());
        if (events.Count == 0)
            return;

        var eventActor = auditContext.Actor ?? actor;
        foreach (var e in events)
        {
            e.ActorGuid = eventActor;
            e.OccurredAtUtc = nowUtc;
        }

        var note = auditContext.DrainNote();

        foreach (var entry in BuildChangeLog(events, correlationId, note))
            context.Add(entry);

        var outbox = BuildOutbox(events, correlationId, nowUtc);
        if (outbox is not null)
            context.Add(outbox);

        foreach (var e in events.OfType<AssignmentChangeEvent>())
        {
            var dedicatedMessage = ToDedicatedNotificationOutbox(e, correlationId, nowUtc);
            if (dedicatedMessage is not null)
                context.Add(dedicatedMessage);
        }
    }

    private static void StampAuditColumns(DbContext context, DateTime nowUtc, Guid actor)
    {
        foreach (var entry in context.ChangeTracker.Entries<IAuditable>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                entry.Property(nameof(IAuditable.LastModifiedAtUtc)).CurrentValue = nowUtc;
                entry.Property(nameof(IAuditable.LastModifiedByGuid)).CurrentValue = actor;
            }
        }
    }

    private static List<IDomainEvent> DrainDomainEvents(DbContext context)
    {
        var aggregates = context.ChangeTracker
            .Entries<IHasDomainEvents>()
            .Where(e => e.Entity.DomainEvents.Count > 0)
            .Select(e => e.Entity)
            .ToList();

        var events = aggregates.SelectMany(a => a.DomainEvents).ToList();

        foreach (var aggregate in aggregates)
            aggregate.ClearDomainEvents();

        return events;
    }

    private static IEnumerable<AssignmentChangeLogEntry> BuildChangeLog(
        IReadOnlyList<IDomainEvent> events, Guid correlationId, string? note)
    {
        var noteToStamp = note;
        foreach (var e in events.OfType<AssignmentChangeEvent>())
        {
            yield return ToChangeLogEntry(e, correlationId, noteToStamp);
            noteToStamp = null;
        }
    }

    private static AssignmentChangeLogEntry ToChangeLogEntry(AssignmentChangeEvent e, Guid correlationId, string? note)
    {
        var (kind, systemGenerated, fields) = Classify(e);

        return new AssignmentChangeLogEntry
        {
            AssignmentId = e.AssignmentId,
            CorrelationId = correlationId,
            ActorGuid = e.ActorGuid,
            OccurredAtUtc = e.OccurredAtUtc,
            Kind = kind,
            IsSystemGenerated = systemGenerated,
            Note = note,
            Fields = fields,
        };
    }

    private static (AssignmentChangeKind Kind, bool System, List<AuditFieldChange> Fields) Classify(
        AssignmentChangeEvent e) => e switch
        {
            AssignmentRenamed x => (AssignmentChangeKind.Renamed, false,
                [new() { Field = AuditFieldKeys.Name, From = x.OldName, To = x.NewName }]),

            AssignmentDescriptionChanged x => (AssignmentChangeKind.DescriptionChanged, false,
                [new() { Field = AuditFieldKeys.Description, From = x.OldDescription, To = x.NewDescription }]),

            AssignmentProgressChanged x => (AssignmentChangeKind.ProgressChanged, x.IsSystemGenerated,
                [new() { Field = AuditFieldKeys.PercentFinished, From = x.OldPercent.ToString(), To = x.NewPercent.ToString() }]),

            AssignmentStateChanged x => (StateKind(x.OldState, x.NewState), x.IsSystemGenerated,
                [new() { Field = AuditFieldKeys.State, From = x.OldState.ToString(), To = x.NewState.ToString() }]),

            AssignmentDatesChanged x => (AssignmentChangeKind.DatesChanged, false,
            [
                new() { Field = AuditFieldKeys.DateStarted, From = x.OldStarted?.ToString("o"), To = x.NewStarted?.ToString("o") },
            new() { Field = AuditFieldKeys.DateOfExpectedCompletion, From = x.OldExpected?.ToString("o"), To = x.NewExpected?.ToString("o") },
        ]),

            AssignmentCategoryChanged x => (AssignmentChangeKind.CategoryChanged, false,
                [new() { Field = AuditFieldKeys.Category, From = x.OldCategoryName, To = x.NewCategoryName }]),

            AssignmentResponsibleChanged x => (AssignmentChangeKind.ResponsibleChanged, false,
                [new()
            {
                Field = AuditFieldKeys.Responsible,
                From = x.OldResponsible.ToString(),
                To = x.NewResponsible.ToString(),
            }]),

            AssignmentTagsChanged x => (AssignmentChangeKind.TagsChanged, false,
                [new() { Field = AuditFieldKeys.Tags, From = string.Join(", ", x.OldTagNames), To = string.Join(", ", x.NewTagNames) }]),

            PersonAssigned x => (AssignmentChangeKind.PersonAssigned, false,
                [new() { Field = AuditFieldKeys.ForRelationship(x.Relationship), To = x.PersonGuid.ToString(), ToLabel = x.PersonName }]),

            PersonUnassigned x => (AssignmentChangeKind.PersonUnassigned, false,
                [new() { Field = AuditFieldKeys.ForRelationship(x.Relationship), From = x.PersonGuid.ToString(), FromLabel = x.PersonName }]),

            SectionAttached x => (AssignmentChangeKind.SectionAttached, false,
                [new() { Field = AuditFieldKeys.Section, From = null, To = x.SectionName }]),

            SectionDetached x => (AssignmentChangeKind.SectionDetached, false,
                [new() { Field = AuditFieldKeys.Section, From = x.SectionName, To = null }]),

            AssignmentShared x => (AssignmentChangeKind.Shared, false,
                [new() { Field = AuditFieldKeys.Department, To = x.DepartmentId.ToString(), ToLabel = x.DepartmentName }]),

            AssignmentUnshared x => (AssignmentChangeKind.Unshared, false,
                [new() { Field = AuditFieldKeys.Department, From = x.DepartmentId.ToString(), FromLabel = x.DepartmentName }]),

            AssignmentCreated x => (AssignmentChangeKind.Created, false,
                [new() { Field = AuditFieldKeys.Code, To = x.Code }, new() { Field = AuditFieldKeys.Name, To = x.Name }]),

            SubAssignmentCreated x => (AssignmentChangeKind.SubAssignmentCreated, true,
                [new() { Field = AuditFieldKeys.SubAssignment, To = x.ChildCode, ToLabel = x.ChildName }]),

            SubAssignmentCanceled x => (AssignmentChangeKind.SubAssignmentCanceled, true,
                [new() { Field = AuditFieldKeys.SubAssignment, From = x.ChildCode, FromLabel = x.ChildName }]),

            AttachmentAdded x => (AssignmentChangeKind.AttachmentAdded, false,
                [new() { Field = AuditFieldKeys.Attachment, To = x.FileName }]),

            AttachmentRemoved x => (AssignmentChangeKind.AttachmentRemoved, false,
                [new() { Field = AuditFieldKeys.Attachment, From = x.FileName }]),

            AssignmentNoteAdded => (AssignmentChangeKind.NoteAdded, false, []),

            AssignmentSubmittedForReview => (AssignmentChangeKind.SubmittedForReview, false, []),

            AssignmentReviewRejected => (AssignmentChangeKind.ReviewRejected, false, []),

            _ => throw new NotSupportedException($"Unmapped assignment change event: {e.GetType().Name}"),
        };

    private static AssignmentChangeKind StateKind(State oldState, State newState) => newState switch
    {
        State.Completed => AssignmentChangeKind.Completed,
        State.Canceled => AssignmentChangeKind.Canceled,
        State.Ongoing when oldState is State.Completed or State.Canceled => AssignmentChangeKind.Reopened,
        _ => AssignmentChangeKind.StateChanged,
    };

    private static OutboxMessage? ToDedicatedNotificationOutbox(AssignmentChangeEvent e, Guid correlationId, DateTime nowUtc) => e switch
    {
        AssignmentCreated x => DedicatedMessage(
            AssignmentCreatedNotification.MessageType,
            new AssignmentCreatedNotification(x.AssignmentId), correlationId, nowUtc),

        AssignmentSubmittedForReview x => DedicatedMessage(
            AssignmentReviewSubmittedNotification.MessageType,
            new AssignmentReviewSubmittedNotification(x.AssignmentId, x.ActorGuid), correlationId, nowUtc),

        AssignmentReviewRejected x => DedicatedMessage(
            AssignmentReviewRejectedNotification.MessageType,
            new AssignmentReviewRejectedNotification(x.AssignmentId, x.ActorGuid), correlationId, nowUtc),

        AttachmentAdded x => DedicatedMessage(
            AttachmentAddedNotification.MessageType,
            new AttachmentAddedNotification(x.AssignmentId, x.FileName), correlationId, nowUtc),

        AssignmentShared x => DedicatedMessage(
            AssignmentSharedNotification.MessageType,
            new AssignmentSharedNotification(x.AssignmentId, x.DepartmentId), correlationId, nowUtc),

        AssignmentUnshared x => DedicatedMessage(
            AssignmentUnsharedNotification.MessageType,
            new AssignmentUnsharedNotification(x.AssignmentId, x.DepartmentId), correlationId, nowUtc),

        _ => null,
    };

    private static OutboxMessage DedicatedMessage(string type, object payload, Guid correlationId, DateTime nowUtc)
        => new()
        {
            CorrelationId = correlationId,
            OccurredAtUtc = nowUtc,
            Type = type,
            Payload = JsonSerializer.Serialize(payload, JsonOptions),
        };

    private static OutboxMessage? BuildOutbox(
        IReadOnlyList<IDomainEvent> events, Guid correlationId, DateTime nowUtc)
    {
        var assignmentEvents = events.OfType<AssignmentChangeEvent>().ToList();
        if (assignmentEvents.Count == 0)
            return null;

        var userEvents = assignmentEvents
            .Where(e => e.EmitsEditNotification)
            .ToList();
        if (userEvents.Count == 0)
            return null;

        var assignmentId = userEvents[0].AssignmentId;
        var actor = userEvents[0].ActorGuid;

        var added = userEvents.OfType<PersonAssigned>()
            .Select(x => new PersonRelationChange(x.PersonGuid, x.Relationship)).ToList();
        var removed = userEvents.OfType<PersonUnassigned>()
            .Select(x => new PersonRelationChange(x.PersonGuid, x.Relationship)).ToList();

        var completed = userEvents
            .OfType<AssignmentStateChanged>()
            .Any(x => x.NewState == State.Completed);

        var changedFields = userEvents
            .Select(e => e.GetType().Name)
            .Distinct()
            .ToList();

        var notification = new AssignmentEditedNotification(
            assignmentId, actor, nowUtc, completed, added, removed, changedFields);

        return new OutboxMessage
        {
            CorrelationId = correlationId,
            OccurredAtUtc = nowUtc,
            Type = AssignmentEditedNotification.MessageType,
            Payload = JsonSerializer.Serialize(notification, JsonOptions),
        };
    }
}
