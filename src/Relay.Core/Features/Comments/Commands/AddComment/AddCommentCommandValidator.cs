using FluentValidation;

namespace Relay.Core.Features.Comments.Commands.AddComment;

public class AddCommentCommandValidator : AbstractValidator<AddCommentCommand>
{
    public AddCommentCommandValidator()
    {
        RuleFor(x => x.AssignmentId)
            .GreaterThan(0)
            .WithMessage("AssignmentId must be greater than 0");

        RuleFor(x => x.Text)
            .NotEmpty()
            .WithMessage("Text is required")
            .MaximumLength(10000)
            .WithMessage("Text must not exceed 10000 characters.")
            .Must(text => !string.IsNullOrWhiteSpace(text))
            .WithMessage("Text must not be empty or whitespace");

        RuleFor(x => x.AuthorGuid)
            .NotEmpty()
            .WithMessage("AuthorGuid is required");

        RuleFor(x => x.IdempotencyKey)
            .MaximumLength(128)
            .When(x => !string.IsNullOrWhiteSpace(x.IdempotencyKey))
            .WithMessage("IdempotencyKey must be at most 128 characters.");
    }
}
