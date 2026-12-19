using Hangfire;
using Microsoft.Extensions.Logging;
using Relay.Core.Common.Security;
using Relay.Core.Extensions;
using Relay.Core.Common.Extensions;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Mentions;
using Relay.Core.Features.Notifications.Models;

namespace Relay.Core.Features.Notifications;

/// <summary>The "Mention".</summary>
public partial class EmailNotificationService
{
    /// <summary>
    /// The "Mention": a short notice to each mentioned person who may open the
    /// task, whatever their per-task settings; regular notices are not affected. Someone in
    /// <paramref name="addedByMention"/> reads that they were also added to Informed.
    /// </summary>
    public async Task NotifyMentionedAsync(
        int assignmentId, IReadOnlyList<Guid> mentioned, IReadOnlyList<Guid> addedByMention, Guid authorGuid,
        MentionSource source, CancellationToken cancellationToken = default)
    {
        try
        {
            var enabled = await MentionNoticeRecipientsAsync(mentioned.Where(g => g != authorGuid && g != Guid.Empty));
            var recipients = new List<Guid>();
            foreach (var guid in mentioned.Distinct().Where(enabled.Contains))
                if (await unitOfWork.AssignmentRepository.IsVisibleToPersonAsync(assignmentId, guid, cancellationToken))
                    recipients.Add(guid);
            if (recipients.Count == 0)
                return;

            var assignment = await unitOfWork.AssignmentRepository.GetByIdAsync(assignmentId);
            var author = await MapPersonBo(authorGuid);
            var subject = Subject(assignment, "Mention");

            // Two mails, as the added read a different line; one in-app dispatch for all, written once both are
            // ready (see SendAsync).
            var added = addedByMention.ToHashSet();
            var mails = new List<(string Body, List<string> To)>();
            foreach (var group in recipients.GroupBy(added.Contains))
            {
                var to = await MailsOfAsync(group);
                if (to.Count == 0)
                    continue;
                mails.Add((await RenderTemplateAsync("Mentioned", new MentionedEmailData
                {
                    AssignmentCode = assignment.Code.SeparateCodeForView(),
                    AssignmentName = assignment.Name,
                    AssignmentUri = BuildDetailUri(assignment.Id),
                    AuthorName = author.DisplayName,
                    Where = source == MentionSource.Comment ? "in a comment" : "in the task description",
                    Added = group.Key,
                }), to));
            }

            if (await AddInAppNotificationsAsync(recipients, NotificationType.Mentioned, subject, assignment.Id))
                return;

            foreach (var (body, to) in mails)
                backgroundJobClient.Enqueue(() => emailService.SendEmailAsync(subject, body, to, cancellationToken));

            logger.LogInformation("Enqueued Mentioned notification on assignment {AssignmentId} to {RecipientCount} people",
                assignmentId, recipients.Count);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send Mentioned notification on assignment {AssignmentId}", assignmentId);
            throw;
        }
    }

    /// <summary>
    /// Of <paramref name="people"/>, those the Mention reaches: none while the super-admin switch is off;
    /// otherwise everyone who hasn't turned it off in Profilee (no row yet = on).
    /// </summary>
    private async Task<HashSet<Guid>> MentionNoticeRecipientsAsync(IEnumerable<Guid> people)
    {
        var list = people.Distinct().ToList();
        if (list.Count == 0 || !(switches?.MentionNotices ?? true))
            return [];

        var rows = await unitOfWork.PeopleRepository.GetByGuidsAsync(list);
        return list.Where(g => !rows.TryGetValue(g, out var p) || !p.MentionNoticesOff).ToHashSet();
    }
}
