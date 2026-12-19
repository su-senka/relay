using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Relay.Core.Common.Security;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Notifications;

namespace Relay.Infra.Persistence;

public sealed class AuditSaveChangesInterceptor(ICurrentUserAccessor currentUser, IAuditContext auditContext) : SaveChangesInterceptor
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// A pending notice this close to going out is left alone: the outbox job may already hold it.
    /// </summary>
    private static readonly TimeSpan DispatchMargin = TimeSpan.FromSeconds(15);

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var context = eventData.Context;
        if (context is not null && Audit(context) is { } held)
        {
            var pending = await Pending(context, held).FirstOrDefaultAsync(cancellationToken);
            Coalesce(context, held, pending);
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is { } context && Audit(context) is { } held)
            Coalesce(context, held, Pending(context, held).FirstOrDefault());

        return base.SavingChanges(eventData, result);
    }

    /// <summary>An edit notice held back to merge with the same person's further quick edits.</summary>
    private sealed record HeldEdit(OutboxMessage Message, AssignmentEditedNotification Notification, TimeSpan Window);

    /// <returns>The edit notice when it waits for merging; it is then not yet added.</returns>
    private HeldEdit? Audit(DbContext context)
    {
        var nowUtc = DateTime.UtcNow;
        var actor = currentUser.UserId ?? Guid.Empty;

        StampAuditColumns(context, nowUtc, actor);

        var correlationId = Guid.NewGuid();

        var events = DrainDomainEvents(context);
        events.AddRange(auditContext.DrainEvents());
        var window = auditContext.CoalesceEditNotifications;
        auditContext.CoalesceEditNotifications = null;
        if (events.Count == 0)
            return null;

        var eventActor = auditContext.Actor ?? actor;
        foreach (var e in events)
        {
            e.ActorGuid = eventActor;
            e.OccurredAtUtc = nowUtc;
        }

        // Cleaned where it is stored, as descriptions and comments are: the change log, History, the report and every mail read this one copy.
        var drained = auditContext.DrainNote();
        var note = string.IsNullOrEmpty(drained) ? drained : RichHtmlPolicy.Sanitize(drained);

        foreach (var entry in BuildChangeLog(events, correlationId, note))
            context.Add(entry);

        HeldEdit? held = null;
        if (BuildOutbox(events, correlationId, nowUtc, note) is var (outbox, notification))
        {
            if (window > TimeSpan.Zero)
                held = new HeldEdit(outbox, notification, window.Value);
            else
                context.Add(outbox);
        }

        foreach (var cascade in BuildCascadeOutbox(events, correlationId, nowUtc, note))
            context.Add(cascade);

        foreach (var e in events.OfType<AssignmentChangeEvent>())
        {
            var dedicatedMessage = ToDedicatedNotificationOutbox(e, correlationId, nowUtc, note);
            if (dedicatedMessage is not null)
                context.Add(dedicatedMessage);
        }

        return held;
    }

    private static IQueryable<OutboxMessage> Pending(DbContext context, HeldEdit held)
    {
        var key = held.Message.CoalesceKey;
        var safe = held.Notification.OccurredAtUtc + DispatchMargin;
        return context.Set<OutboxMessage>()
            .Where(m => m.CoalesceKey == key && m.ProcessedAtUtc == null && m.NotBeforeUtc > safe)
            .OrderByDescending(m => m.Id);
    }

    /// <summary>
    /// Several quick edits by one person on one task go out as one e-mail: this one merges into the notice still waiting, and the wait starts again.
    /// </summary>
    private static void Coalesce(DbContext context, HeldEdit held, OutboxMessage? pending)
    {
        var notBefore = held.Notification.OccurredAtUtc + held.Window;
        if (pending is null)
        {
            held.Message.NotBeforeUtc = notBefore;
            context.Add(held.Message);
            return;
        }

        var earlier = JsonSerializer.Deserialize<AssignmentEditedNotification>(pending.Payload, JsonOptions);
        if (earlier is null)
        {
            held.Message.NotBeforeUtc = notBefore;
            context.Add(held.Message);
            return;
        }

        pending.Payload = JsonSerializer.Serialize(earlier.MergeWith(held.Notification), JsonOptions);
        pending.NotBeforeUtc = notBefore;
    }

    /// <summary>
    /// A change the aggregate raised itself counts as a change of its row, even when it lives only
    /// in child rows (people, sections, tags, departments): stamping makes EF update the row, which checks
    /// and bumps its RowVersion. Left Unchanged, a stale save of those would silently overwrite a
    /// newer one. Pins, attachments and sub-task records raise nothing
    /// on the aggregate, so they never cause a conflict.
    /// </summary>
    private static void StampAuditColumns(DbContext context, DateTime nowUtc, Guid actor)
    {
        foreach (var entry in context.ChangeTracker.Entries<IAuditable>())
        {
            var changedInChildRows = entry.State == EntityState.Unchanged
                && entry.Entity is IHasDomainEvents { DomainEvents.Count: > 0 };
            if (entry.State is EntityState.Added or EntityState.Modified || changedInChildRows)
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
        var changes = events.OfType<AssignmentChangeEvent>().ToList();
        // The note goes with the change a person made, not with what it carried along (a cascade,
        // the parent's record of a sub-task), whichever the change tracker happens to list first.
        var noteTarget = changes.FirstOrDefault(e => e is not IFollowOnEvent) ?? changes.FirstOrDefault();
        foreach (var e in changes)
            yield return ToChangeLogEntry(e, correlationId, ReferenceEquals(e, noteTarget) ? note : null);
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

            AssignmentPositionChanged x => (AssignmentChangeKind.OwnerChanged, false,
                [new() { Field = AuditFieldKeys.Owner, From = x.OldLabel, To = x.NewLabel }]),

            AssignmentResponsibleChanged x => (AssignmentChangeKind.ResponsibleChanged, false,
                [new()
            {
                Field = AuditFieldKeys.Responsible,
                From = x.OldResponsible.ToString(),
                FromLabel = x.OldName,
                To = x.NewResponsible.ToString(),
                ToLabel = x.NewName,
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

            AssignmentLocked x => (AssignmentChangeKind.Locked, false,
                [new() { Field = AuditFieldKeys.Lock, To = x.LockedByGuid.ToString() }]),

            AssignmentUnlocked x => (AssignmentChangeKind.Unlocked, false,
                [new() { Field = AuditFieldKeys.Lock, From = DateTime.SpecifyKind(x.PreviouslyLockedAtUtc, DateTimeKind.Utc).ToString("o") }]),

            AssignmentCreated x => (AssignmentChangeKind.Created, false,
                [new() { Field = AuditFieldKeys.Code, To = x.Code }, new() { Field = AuditFieldKeys.Name, To = x.Name }]),

            AssignmentTransferredIn x => (AssignmentChangeKind.TransferredIn, false,
                [new() { Field = AuditFieldKeys.Code, From = x.OriginCode, To = x.Code }]),

            // A person did these to the child, so they are not system changes: History shows them
            // without the switch. Rows written before that say system; the history
            // query reads them the same way.
            SubAssignmentCreated x => (AssignmentChangeKind.SubAssignmentCreated, false,
                [new() { Field = AuditFieldKeys.SubAssignment, To = x.ChildCode, ToLabel = x.ChildName }]),

            SubAssignmentCompleted x => (AssignmentChangeKind.SubAssignmentCompleted, false,
                [new() { Field = AuditFieldKeys.SubAssignment, To = x.ChildCode, ToLabel = x.ChildName }]),

            SubAssignmentCanceled x => (AssignmentChangeKind.SubAssignmentCanceled, false,
                [new() { Field = AuditFieldKeys.SubAssignment, To = x.ChildCode, ToLabel = x.ChildName }]),

            SubAssignmentReopened x => (AssignmentChangeKind.SubAssignmentReopened, false,
                [new() { Field = AuditFieldKeys.SubAssignment, To = x.ChildCode, ToLabel = x.ChildName }]),

            SubAssignmentDeleted x => (AssignmentChangeKind.SubAssignmentDeleted, false,
                [new() { Field = AuditFieldKeys.SubAssignment, From = x.ChildCode, FromLabel = x.ChildName }]),

            AssignmentCanceledByAncestor x => (AssignmentChangeKind.CanceledByAncestor, false,
            [
                new() { Field = AuditFieldKeys.State, From = x.OldState.ToString(), To = State.Canceled.ToString() },
                new() { Field = AuditFieldKeys.Ancestor, To = x.AncestorCode, ToLabel = x.AncestorName },
            ]),

            AssignmentRestoredWithAncestor x => (AssignmentChangeKind.RestoredWithAncestor, false,
            [
                new() { Field = AuditFieldKeys.State, From = State.Canceled.ToString(), To = x.NewState.ToString() },
                new() { Field = AuditFieldKeys.Ancestor, To = x.AncestorCode, ToLabel = x.AncestorName },
            ]),

            AttachmentAdded x => (AssignmentChangeKind.AttachmentAdded, false,
                [new() { Field = AuditFieldKeys.Attachment, To = x.FileName }]),

            AttachmentRemoved x => (AssignmentChangeKind.AttachmentRemoved, false,
                [new() { Field = AuditFieldKeys.Attachment, From = x.FileName }]),

            AttachmentRestored x => (AssignmentChangeKind.AttachmentRestored, false,
                [new() { Field = AuditFieldKeys.Attachment, To = x.FileName }]),

            // The id, so the history can leave out a task the reader may not open; code and name as the label.
            AssignmentLinked x => (AssignmentChangeKind.LinkAdded, x.IsSystemGenerated,
                [new() { Field = AuditFieldKeys.Link, To = x.OtherId.ToString(), ToLabel = $"{x.OtherCode} {x.OtherName}" }]),

            AssignmentUnlinked x => (AssignmentChangeKind.LinkRemoved, false,
                [new() { Field = AuditFieldKeys.Link, From = x.OtherId.ToString(), FromLabel = $"{x.OtherCode} {x.OtherName}" }]),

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

    private static OutboxMessage? ToDedicatedNotificationOutbox(
        AssignmentChangeEvent e, Guid correlationId, DateTime nowUtc, string? note) => e switch
    {
        AssignmentCreated x => DedicatedMessage(
            AssignmentCreatedNotification.MessageType,
            new AssignmentCreatedNotification(x.AssignmentId), correlationId, nowUtc),

        AssignmentSubmittedForReview x => DedicatedMessage(
            AssignmentReviewSubmittedNotification.MessageType,
            new AssignmentReviewSubmittedNotification(x.AssignmentId, x.ActorGuid, NullIfBlank(note)), correlationId, nowUtc),

        AssignmentReviewRejected x => DedicatedMessage(
            AssignmentReviewRejectedNotification.MessageType,
            new AssignmentReviewRejectedNotification(x.AssignmentId, x.ActorGuid, NullIfBlank(note)), correlationId, nowUtc),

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

    private static (OutboxMessage Message, AssignmentEditedNotification Notification)? BuildOutbox(
        IReadOnlyList<IDomainEvent> events, Guid correlationId, DateTime nowUtc, string? note)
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
        var byMention = userEvents.OfType<PersonAssigned>().Where(x => x.ByMention).Select(x => x.PersonGuid).Distinct().ToList();

        var completed = userEvents
            .OfType<AssignmentStateChanged>()
            .Any(x => x.NewState == State.Completed);

        var changedFields = userEvents
            .Select(e => e.GetType().Name)
            .Distinct()
            .ToList();

        var changes = userEvents
            .SelectMany(e => Classify(e).Fields)
            .Where(f => f.From != f.To)
            .ToList();

        // "… a N sub-tasks": what this change carried along, for the ancestor's own notice.
        var cascaded = assignmentEvents.Where(e => CascadeAncestor(e) == assignmentId).ToList();

        var notification = new AssignmentEditedNotification(
            assignmentId, actor, nowUtc, completed, added, removed, changedFields, changes, NullIfBlank(note),
            cascaded.Count, cascaded.Any(e => e is AssignmentCanceledByAncestor), byMention);

        return (new OutboxMessage
        {
            CorrelationId = correlationId,
            OccurredAtUtc = nowUtc,
            Type = AssignmentEditedNotification.MessageType,
            Payload = JsonSerializer.Serialize(notification, JsonOptions),
            CoalesceKey = $"edit:{assignmentId}:{actor}",
        }, notification);
    }

    private static int? CascadeAncestor(AssignmentChangeEvent e) => e switch
    {
        AssignmentCanceledByAncestor x => x.AncestorId,
        AssignmentRestoredWithAncestor x => x.AncestorId,
        _ => null,
    };

    private static IEnumerable<OutboxMessage> BuildCascadeOutbox(
        IReadOnlyList<IDomainEvent> events, Guid correlationId, DateTime nowUtc, string? note)
    {
        var cascades = events.OfType<AssignmentChangeEvent>()
            .Where(e => CascadeAncestor(e) is not null)
            .GroupBy(e => CascadeAncestor(e)!.Value);

        foreach (var g in cascades)
        {
            var payload = new AssignmentCascadeNotification(
                g.Key, g.First().ActorGuid, g.First() is AssignmentCanceledByAncestor,
                g.Select(e => e.AssignmentId).Distinct().ToList(), NullIfBlank(note));
            yield return DedicatedMessage(AssignmentCascadeNotification.MessageType, payload, correlationId, nowUtc);
        }
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
