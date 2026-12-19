using System.Text.Json;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Relay.Core.Common.Jobs;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Notifications;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.Persistence;

public sealed class OutboxProcessor(
    RelayContext db,
    IAssignmentEditedNotifier notifier,
    IEmailNotificationService emailNotifier,
    ICurrentDispatchContext dispatchContext,
    ILogger<OutboxProcessor> logger)
{
    private const int BatchSize = 50;
    private const int MaxAttempts = 5;
    private const string LegacyPushDispatchType = "PushDispatch";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    // DATA-02: the job runs every 10 s. An overlapping trigger fails to get the lock and is deleted; the next one
    // picks up the rest. Per-message failures are counted in Attempts (MaxAttempts), so Hangfire's retry is not needed.
    [DisableConcurrentExecution(timeoutInSeconds: 0)]
    [AutomaticRetry(Attempts = 0, OnAttemptsExceeded = AttemptsExceededAction.Delete)]
    public async Task ProcessPendingAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var pending = await db.Set<OutboxMessage>()
            .Where(m => m.ProcessedAtUtc == null && m.Attempts < MaxAttempts && (m.NotBeforeUtc == null || m.NotBeforeUtc <= now))
            .OrderBy(m => m.Id)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        foreach (var message in pending)
        {
            try
            {
                using (dispatchContext.BeginScope($"outbox:{message.Id}"))
                {
                    await DispatchAsync(message, cancellationToken);
                }

                message.ProcessedAtUtc = DateTime.UtcNow;
                message.Error = null;
            }
            catch (Exception ex)
            {
                message.Attempts++;
                message.Error = ex.Message;
                logger.LogError(ex,
                    "Outbox dispatch failed for message {MessageId} (attempt {Attempts})",
                    message.Id, message.Attempts);
            }

            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task DispatchAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        switch (message.Type)
        {
            case AssignmentEditedNotification.MessageType:
                var notification = Deserialize<AssignmentEditedNotification>(message);
                if (notification.HasContent)
                    await notifier.NotifyAsync(notification, cancellationToken);
                break;

            case AssignmentCreatedNotification.MessageType:
                var created = Deserialize<AssignmentCreatedNotification>(message);
                await emailNotifier.NotifyAssignmentCreatedAsync(created.AssignmentId, cancellationToken);
                break;

            case AssignmentReviewSubmittedNotification.MessageType:
                var submitted = Deserialize<AssignmentReviewSubmittedNotification>(message);
                await emailNotifier.NotifyReviewSubmittedAsync(
                    submitted.AssignmentId, submitted.ActorGuid, submitted.Note, cancellationToken);
                break;

            case AssignmentReviewRejectedNotification.MessageType:
                var rejected = Deserialize<AssignmentReviewRejectedNotification>(message);
                await emailNotifier.NotifyReviewRejectedAsync(
                    rejected.AssignmentId, rejected.ActorGuid, rejected.Note, cancellationToken);
                break;

            case AttachmentAddedNotification.MessageType:
                var attachmentAdded = Deserialize<AttachmentAddedNotification>(message);
                await emailNotifier.NotifyAttachmentAddedAsync(
                    attachmentAdded.AssignmentId, attachmentAdded.FileName, cancellationToken);
                break;

            case AssignmentSharedNotification.MessageType:
                var shared = Deserialize<AssignmentSharedNotification>(message);
                await emailNotifier.NotifyAssignmentSharedAsync(shared.AssignmentId, shared.DepartmentId, cancellationToken);
                break;

            case AssignmentUnsharedNotification.MessageType:
                var unshared = Deserialize<AssignmentUnsharedNotification>(message);
                await emailNotifier.NotifyAssignmentUnsharedAsync(unshared.AssignmentId, unshared.DepartmentId, cancellationToken);
                break;

            case AssignmentCascadeNotification.MessageType:
                await emailNotifier.NotifyCascadeAsync(Deserialize<AssignmentCascadeNotification>(message), cancellationToken);
                break;

            case LegacyPushDispatchType:
                // iPhone push went with the mobile app. Rows queued before the upgrade
                // are marked done instead of failing five times.
                logger.LogInformation("Skipping legacy push outbox message {MessageId}", message.Id);
                break;

            default:
                throw new InvalidOperationException($"Unknown outbox message type '{message.Type}'.");
        }
    }

    private static T Deserialize<T>(OutboxMessage message)
        => JsonSerializer.Deserialize<T>(message.Payload, JsonOptions)
           ?? throw new InvalidOperationException($"Outbox message {message.Id} has an unreadable payload.");
}
