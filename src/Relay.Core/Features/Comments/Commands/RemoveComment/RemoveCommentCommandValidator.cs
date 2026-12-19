using FluentValidation;

namespace Relay.Core.Features.Comments.Commands.RemoveComment;

public class RemoveCommentCommandValidator : AbstractValidator<RemoveCommentCommand>
{
    public RemoveCommentCommandValidator()
    {
        RuleFor(x => x.CommentId)
            .GreaterThan(0)
            .WithMessage("CommentId must be greater than 0");

        RuleFor(x => x.AuthorGuid)
            .NotEmpty()
            .WithMessage("AuthorGuid is required");
    }
}
