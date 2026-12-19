using System.Linq.Expressions;
using FluentValidation;
using FluentValidation.Results;
using Hangfire;
using Relay.Core.Common.Messaging;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Comments.Idempotency;
using Relay.Core.Features.Comments.Mapping;
using Relay.Core.Features.Comments.Models;
using Relay.Core.Features.Notifications;
using Relay.Core.Features.Comments.Contracts.Commands.AddComment;
using Relay.Core.Features.Assignments.Commands.InlineEdit;
using Relay.Core.Features.Mentions;

namespace Relay.Core.Features.Comments.Commands.AddComment;

public class AddCommentHandler(
    ICommentsMapper commentsMapper,
    IUnitOfWork unitOfWork,
    ICommentIdempotency idempotency,
    IBackgroundJobClient backgroundJobClient,
    IRichRefNormalizer? refs = null,
    IMentionService? mentions = null,
    InlineEditSession? session = null,
    MentionOutcome? outcome = null) : IRequestHandler<AddCommentCommand, AddCommentResponse>
{
    public async Task<AddCommentResponse> Handle(AddCommentCommand request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey) &&
            idempotency.TryGetExistingCommentId(
                request.IdempotencyKey,
                request.AssignmentId,
                request.AuthorGuid,
                out var existingId))
        {
            return new AddCommentResponse { Id = existingId, Created = false };
        }

        var sanitizedText = RichHtmlPolicy.Sanitize(request.Text);
        if (refs is not null)
            sanitizedText = await refs.NormalizeAsync(sanitizedText, request.AssignmentId, cancellationToken);

        if (string.IsNullOrWhiteSpace(StripTags(sanitizedText)))
            throw new ValidationException([new ValidationFailure(nameof(request.Text), "Comment text must not be empty after sanitization.")]);

        // Mentioned people not on the task join it as Informed, before the comment.
        var author = Guid.TryParse(request.AuthorGuid, out var g) ? g : Guid.Empty;
        var mentioned = mentions?.NewMentions(null, sanitizedText, author) ?? [];
        IReadOnlyList<Guid> added = [];
        if (mentioned.Count > 0 && mentions is not null && session is not null)
            await session.RunAsync(request.AssignmentId, async a =>
            {
                added = mentions.Outsiders(a, mentioned);
                await mentions.AddAsInformedAsync(a, added);
            }, cancellationToken, people: mentioned);

        var bo = new CreateCommentBo
        {
            AssignmentId = request.AssignmentId,
            Text = sanitizedText,
            AuthorGuid = request.AuthorGuid
        };

        var comment = commentsMapper.MapCreateCommentBoToComment(bo);
        comment.AssignmentId = bo.AssignmentId;

        await unitOfWork.CommentsRepository.AddAsync(comment);

        var addedByMention = added.ToList();
        backgroundJobClient.Enqueue((Expression<Func<IEmailNotificationService, Task>>)(svc =>
            svc.NotifyCommentAddedAsync(comment.Id, addedByMention, CancellationToken.None)));
        mentions?.EnqueueNotice(request.AssignmentId, mentioned, added, author, MentionSource.Comment);

        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            idempotency.Store(request.IdempotencyKey, request.AssignmentId, request.AuthorGuid, comment.Id);
        }

        return new AddCommentResponse { Id = comment.Id, Created = true, AddedInformed = outcome?.AddedInformed ?? [] };
    }

    private static string StripTags(string html) =>
        System.Text.RegularExpressions.Regex.Replace(html, "<[^>]*>", string.Empty)
              .Replace("&nbsp;", " ")
              .Trim();
}
