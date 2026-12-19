using System.Linq.Expressions;
using FluentValidation;
using FluentValidation.Results;
using Ganss.Xss;
using Hangfire;
using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Comments.Idempotency;
using Relay.Core.Features.Comments.Mapping;
using Relay.Core.Features.Comments.Models;
using Relay.Core.Features.Notifications;
using Relay.Core.Features.Comments.Contracts.Commands.AddComment;

namespace Relay.Core.Features.Comments.Commands.AddComment;

public class AddCommentHandler(
    ICommentsMapper commentsMapper,
    IUnitOfWork unitOfWork,
    ICommentIdempotency idempotency,
    IBackgroundJobClient backgroundJobClient) : IRequestHandler<AddCommentCommand, AddCommentResponse>
{
    private static readonly HtmlSanitizer Sanitizer = new();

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

        var sanitizedText = Sanitizer.Sanitize(request.Text);

        if (string.IsNullOrWhiteSpace(StripTags(sanitizedText)))
            throw new ValidationException([new ValidationFailure(nameof(request.Text), "Comment text must not be empty after sanitization.")]);

        var bo = new CreateCommentBo
        {
            AssignmentId = request.AssignmentId,
            Text = sanitizedText,
            AuthorGuid = request.AuthorGuid
        };

        var comment = commentsMapper.MapCreateCommentBoToComment(bo);
        comment.AssignmentId = bo.AssignmentId;

        await unitOfWork.CommentsRepository.AddAsync(comment);

        backgroundJobClient.Enqueue((Expression<Func<IEmailNotificationService, Task>>)(svc => svc.NotifyCommentAddedAsync(comment.Id, cancellationToken)));

        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            idempotency.Store(request.IdempotencyKey, request.AssignmentId, request.AuthorGuid, comment.Id);
        }

        return new AddCommentResponse { Id = comment.Id, Created = true };
    }

    private static string StripTags(string html) =>
        System.Text.RegularExpressions.Regex.Replace(html, "<[^>]*>", string.Empty)
              .Replace("&nbsp;", " ")
              .Trim();
}
