using Hangfire;
using Microsoft.Extensions.Logging;
using Relay.Core.Common.Security;
using Relay.Core.Extensions;
using Relay.Core.Common.Extensions;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Notifications.Models;
using Relay.Core.Features.Persons.Models;

namespace Relay.Core.Features.Notifications;

/// <summary>Edits of a task: "Changed", people added and removed, completion, and the cascade to sub-tasks.</summary>
public partial class EmailNotificationService
{
    public async Task NotifyAsync(
        AssignmentEditedNotification n,
        CancellationToken cancellationToken = default)
    {
        var assignment = await unitOfWork.AssignmentRepository
            .GetByIdWithIncludesAsync(n.AssignmentId);

        var actor = await MapPersonBo(n.ActorGuid);
        var note = n.Note ?? string.Empty;

        // A completion is told by "Task completed" alone; a "Changed" only for what else changed in the same save
        //.
        var fields = (n.Changes ?? []).Where(c => !(n.Completed && c.Field == AuditFieldKeys.State)).ToList();
        var changes = await BuildPropertyChangesAsync(assignment, fields);
        var cascadeLine = CascadeLine(n.CascadedCount, n.CascadeCanceled);
        if (changes.Count > 0 || cascadeLine.Length > 0 || (!n.Completed && note.Length > 0))
            await SendMainEditNotification(assignment, n, actor.DisplayName, note, changes, cascadeLine, cancellationToken);

        // Added by a mention: the Mention tells them, unless it is off for them.
        // Nobody hears of adding or removing themselves.
        var toldByMention = await MentionNoticeRecipientsAsync(n.AddedByMention ?? []);
        foreach (var added in n.AddedPeople.Where(p => p.PersonGuid != n.ActorGuid && !toldByMention.Contains(p.PersonGuid)))
            await SendPersonAddedNotification(
                assignment, added.PersonGuid, added.Relationship, actor.DisplayName, note, cancellationToken);

        foreach (var removed in n.RemovedPeople.Where(p => p.PersonGuid != n.ActorGuid))
            await SendPersonRemovedNotification(
                assignment, removed.PersonGuid, removed.Relationship, actor.DisplayName, note, cancellationToken);

        if (n.Completed)
            await SendCompletionNotifications(assignment, n.ActorGuid, actor, note, cancellationToken);
    }

    private async Task<List<PropertyChange>> BuildPropertyChangesAsync(
        Assignment assignment, IReadOnlyList<AuditFieldChange> changes)
    {
        var rows = new List<PropertyChange>(changes.Count);
        foreach (var change in changes)
        {
            var isPerson = EmailChangeLabels.IsPersonField(change.Field);
            var from = isPerson
                ? await PersonNameAsync(change.From, change.FromLabel)
                : EmailChangeLabels.Value(change.Field, change.From, change.FromLabel);
            var to = isPerson
                ? await PersonNameAsync(change.To, change.ToLabel)
                : EmailChangeLabels.Value(change.Field, change.To, change.ToLabel);

            // A dates edit records both dates; the untouched one only differs in its raw form.
            if (from == to)
                continue;

            rows.Add(new PropertyChange
            {
                PropertyName = EmailChangeLabels.Field(change.Field),
                From = from,
                To = to,
                IsRich = EmailChangeLabels.IsRich(change.Field),
            });
        }

        return rows;
    }

    /// <summary>Audit rows keep the person's GUID; the name is only stored for some of them.</summary>
    private async Task<string> PersonNameAsync(string? guid, string? label)
    {
        if (!string.IsNullOrWhiteSpace(label) || !Guid.TryParse(guid, out var personGuid) || personGuid == Guid.Empty)
            return EmailChangeLabels.Value(string.Empty, guid, label);

        var person = await MapPersonBo(personGuid);
        return string.IsNullOrWhiteSpace(person.DisplayName) ? guid! : person.DisplayName;
    }

    /// <summary>
    /// Who hears of a change to the task: its Solvers, Coworker, Informed and its Responsible, each
    /// unless they switched "Task changes" off for it, never whoever made it.
    /// </summary>
    private static Recipients ChangeRecipients(Assignment assignment, Guid actorGuid)
        => Recipients.Of(assignment).Participants().Owner().Wanting(NotificationSettingFlags.OnTaskChange).Except(actorGuid);

    /// <summary>"Along with the task, 3 sub-tasks were canceled too."; empty for none.</summary>
    internal static string CascadeLine(int count, bool canceled)
    {
        if (count <= 0)
            return string.Empty;

        var noun = count == 1 ? "sub-task was" : "sub-tasks were";
        return $"Along with the task, {count} {noun} {(canceled ? "canceled" : "reopened")} too.";
    }

    public async Task NotifyCascadeAsync(AssignmentCascadeNotification n, CancellationToken cancellationToken = default)
    {
        var ancestor = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(n.AncestorId);
        // People on the ancestor got its own change notice, which says how many came along.
        var told = ChangeRecipients(ancestor, n.ActorGuid).ToList().ToHashSet();
        var affected = await unitOfWork.AssignmentRepository.GetForNotificationAsync(n.AssignmentIds);

        var perPerson = new Dictionary<Guid, List<Assignment>>();
        foreach (var a in affected)
        foreach (var guid in ChangeRecipients(a, n.ActorGuid).Except(told).ToList())
        {
            if (!perPerson.TryGetValue(guid, out var list))
                perPerson[guid] = list = [];
            list.Add(a);
        }

        if (perPerson.Count == 0)
            return;

        var actor = await MapPersonBo(n.ActorGuid);
        var what = n.Canceled ? "Parent task canceled" : "Parent task reopened";
        // Their own bell kind.
        var type = n.Canceled ? NotificationType.AncestorCanceled : NotificationType.AncestorReopened;

        foreach (var (guid, assignments) in perPerson)
        {
            // Someone on a sub-task under a lock above them may not open the ancestor: they hear
            // that it happened, not which task it was nor its note.
            var mayOpen = await unitOfWork.AssignmentRepository.IsVisibleToPersonAsync(ancestor.Id, guid, cancellationToken);
            var named = mayOpen ? ancestor : assignments[0];
            var data = new CascadeEmailData
            {
                AuthorName = actor.DisplayName,
                Canceled = n.Canceled,
                Ancestor = mayOpen ? Info(ancestor) : null,
                Assignments = assignments.Select(Info).ToList(),
                Note = mayOpen ? n.Note ?? string.Empty : string.Empty,
            };

            // One notice per person, pointing at the first of their tasks it touched.
            await SendAsync([guid], type, Subject(named, what), assignments[0].Id, "AssignmentCascade", data, cancellationToken);
        }

        ParentAssignmentInfo Info(Assignment a) => new()
        {
            Year = a.Year,
            AssignmentCode = a.Code.SeparateCodeForView(),
            AssignmentName = a.Name,
            AssignmentUri = BuildDetailUri(a.Id),
        };
    }

    private async Task SendMainEditNotification(
        Assignment assignment, AssignmentEditedNotification n, string actorName, string note,
        List<PropertyChange> changes, string cascadeLine, CancellationToken cancellationToken)
    {
        var emailData = BuildMinimalEditEmailData(assignment, actorName, note);
        emailData.PropertyChanges = changes;
        emailData.CascadeLine = cascadeLine;

        // Someone this save added hears of it by "Added to task" alone.
        var recipients = ChangeRecipients(assignment, n.ActorGuid).Except(n.AddedPeople.Select(p => p.PersonGuid)).ToList();

        await SendAsync(recipients, NotificationType.AssignmentEdited, Subject(assignment, "Changed"), assignment.Id,
            "AssignmentEditInfo", emailData, cancellationToken);
    }

    private async Task SendPersonAddedNotification(
        Assignment assignment, Guid personGuid, Relationship relationship, string actorName, string note,
        CancellationToken cancellationToken)
    {
        var emailData = BuildMinimalEditEmailData(assignment, actorName, note);
        emailData.RelationshipType = MapRelationshipType(relationship);

        await SendAsync([personGuid], NotificationType.PersonAdded, Subject(assignment, "Added to task"), assignment.Id,
            "PersonAddedToAssignment", emailData, cancellationToken);
    }

    private async Task SendPersonRemovedNotification(
        Assignment assignment, Guid personGuid, Relationship relationship, string actorName, string note,
        CancellationToken cancellationToken)
    {
        var emailData = BuildMinimalEditEmailData(assignment, actorName, note);
        emailData.RelationshipType = MapRelationshipType(relationship);

        await SendAsync([personGuid], NotificationType.PersonRemoved, Subject(assignment, "Removed from task"), assignment.Id,
            "PersonRemovedFromAssignment", emailData, cancellationToken);
    }

    /// <summary>
    /// "Task completed" to the task's people and its Responsible, and "Sub-task completed" to the parent's: each unless
    /// they switched "Task changes" off, never whoever completed it.
    /// </summary>
    private async Task SendCompletionNotifications(
        Assignment assignment, Guid actorGuid, PersonDto actor, string note, CancellationToken cancellationToken)
    {
        var emailData = BuildMinimalEditEmailData(assignment, actor.DisplayName, note);

        await SendAsync(ChangeRecipients(assignment, actorGuid).ToList(), NotificationType.AssignmentCompleted,
            Subject(assignment, "Task completed"), assignment.Id, "AssignmentCompleted", emailData, cancellationToken);

        if (assignment.ParentId is not { } parentId)
            return;

        var parent = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(parentId);
        emailData.Parent = new ParentAssignmentInfo
        {
            Year = parent.Year,
            AssignmentCode = parent.Code.SeparateCodeForView(),
            AssignmentName = parent.Name,
            AssignmentUri = BuildDetailUri(parent.Id),
        };

        await SendAsync(ChangeRecipients(parent, actorGuid).ToList(), NotificationType.AssignmentCompleted,
            Subject(parent, "Sub-task completed"), parent.Id, "AssignmentChildCompleted", emailData, cancellationToken);
    }

    private static string MapRelationshipType(Relationship relationship) =>
        relationship switch
        {
            Relationship.Solver => "solver",
            Relationship.Coworker => "coworker",
            Relationship.Informed => "informed",
            _ => "none",
        };
}
