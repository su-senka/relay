using Hangfire;
using Microsoft.Extensions.Logging;
using Relay.Core.Common.Security;
using Relay.Core.Extensions;
using Relay.Core.Common.Extensions;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Notifications.Models;

namespace Relay.Core.Features.Notifications;

/// <summary>"New attachment" and "New comment".</summary>
public partial class EmailNotificationService
{
    public async Task NotifyAttachmentAddedAsync(int assignmentId, string fileName, CancellationToken cancellationToken = default)
    {
        try
        {
            var attachment = await unitOfWork.AttachmentsRepository
                .GetByAssignmentAndNameAsync(assignmentId, fileName, cancellationToken);
            if (attachment is null)
            {
                logger.LogInformation(
                    "Skipping AttachmentAdded notification — attachment '{FileName}' on assignment {AssignmentId} no longer exists",
                    fileName, assignmentId);
                return;
            }

            var assignment = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(attachment.AssignmentId);

            // The task's people and its Responsible, each unless they switched
            // "Attachments" off; not whoever added it.
            var recipients = Recipients.Of(assignment).Participants().Owner()
                .Wanting(NotificationSettingFlags.NewAttachments)
                .Except(attachment.AuthorGuid)
                .ToList();
            if (recipients.Count == 0)
                return;

            var author = await MapPersonBo(attachment.AuthorGuid);
            var emailData = new AttachmentAddedEmailData
            {
                Year = assignment.Year,
                AssignmentCode = assignment.Code.SeparateCodeForView(),
                AssignmentName = assignment.Name,
                AssignmentUri = BuildDetailUri(assignment.Id),
                AttachmentName = attachment.Name,
                AuthorName = author.DisplayName,
                DateInserted = attachment.DateInserted.ToCustomFormat()
            };

            await SendAsync(recipients, NotificationType.AttachmentAdded, Subject(assignment, "New attachment"), assignment.Id,
                "AttachmentAdded", emailData, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Failed to send AttachmentAdded notification for attachment '{FileName}' on assignment {AssignmentId}",
                fileName, assignmentId);
            throw;
        }
    }

    public Task NotifyCommentAddedAsync(int commentId, CancellationToken cancellationToken = default)
        => NotifyCommentAddedAsync(commentId, [], cancellationToken);

    /// <param name="addedByMention">
    /// People the comment added as Informed by mentioning them: the Mention tells them, so no "New comment"
    /// while it is on for them.
    /// </param>
    public async Task NotifyCommentAddedAsync(int commentId, IReadOnlyList<Guid> addedByMention, CancellationToken cancellationToken = default)
    {
        try
        {
            var comment = await unitOfWork.CommentsRepository.GetByIdWithAssignmentAsync(commentId);
            var assignment = comment.Assignment;

            // The task's people and its Responsible, each unless they switched
            // "Comments" off; not its author.
            var toldByMention = await MentionNoticeRecipientsAsync(addedByMention);
            var recipients = Recipients.Of(assignment).Participants().Owner()
                .Wanting(NotificationSettingFlags.OnComments)
                .Except(comment.AuthorGuid)
                .Except(toldByMention)
                .ToList();
            if (recipients.Count == 0)
                return;

            var author = await MapPersonBo(comment.AuthorGuid);
            var emailData = new CommentAddedEmailData
            {
                Year = assignment.Year,
                AssignmentCode = assignment.Code.SeparateCodeForView(),
                AssignmentName = assignment.Name,
                AssignmentUri = BuildDetailUri(assignment.Id),
                AuthorName = author.DisplayName,
                CommentText = comment.Text,
                DateCreated = comment.DateCreated.ToCustomFormat()
            };

            await SendAsync(recipients, NotificationType.CommentAdded, Subject(assignment, "New comment"), assignment.Id,
                "CommentAdded", emailData, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send CommentAdded notification for comment {CommentId}", commentId);
            throw;
        }
    }
}
