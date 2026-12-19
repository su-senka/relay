using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Relay.Core.Common.Jobs;
using Relay.Core.Contracts.Push;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Notifications;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.Persistence;

public sealed class OutboxProcessor(
    RelayContext db,
    IAssignmentEditedNotifier notifier,
    IEmailNotificationService emailNotifier,
    IPushNotificationDispatcher pushDispatcher,
    ICurrentDispatchContext dispatchContext,
    ILogger<OutboxProcessor> logger)
{
    private const int BatchSize = 50;
    private const int MaxAttempts = 5;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task ProcessPendingAsync(CancellationToken cancellationToken = default)
    {
        var pending = await db.Set<OutboxMessage>()
            .Where(m => m.ProcessedAtUtc == null && m.Attempts < MaxAttempts)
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
                await notifier.NotifyAsync(notification, cancellationToken);
                break;

            case AssignmentCreatedNotification.MessageType:
                var created = Deserialize<AssignmentCreatedNotification>(message);
                await emailNotifier.NotifyAssignmentCreatedAsync(created.AssignmentId, cancellationToken);
                break;

            case AssignmentReviewSubmittedNotification.MessageType:
                var submitted = Deserialize<AssignmentReviewSubmittedNotification>(message);
                await emailNotifier.NotifyReviewSubmittedAsync(submitted.AssignmentId, submitted.ActorGuid, cancellationToken);
                break;

            case AssignmentReviewRejectedNotification.MessageType:
                var rejected = Deserialize<AssignmentReviewRejectedNotification>(message);
                await emailNotifier.NotifyReviewRejectedAsync(rejected.AssignmentId, rejected.ActorGuid, cancellationToken);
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

            case PushDispatchMessage.MessageType:
                var push = Deserialize<PushDispatchMessage>(message);
                await pushDispatcher.DispatchAsync(
                    push.RecipientIds, push.Title, push.Body, push.Data, cancellationToken);
                break;

            default:
                throw new InvalidOperationException($"Unknown outbox message type '{message.Type}'.");
        }
    }

    private static T Deserialize<T>(OutboxMessage message)
        => JsonSerializer.Deserialize<T>(message.Payload, JsonOptions)
           ?? throw new InvalidOperationException($"Outbox message {message.Id} has an unreadable payload.");
}
