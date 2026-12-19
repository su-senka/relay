using FluentValidation;

namespace Relay.Core.Features.Assignments.Commands.ReviewAssignment;

public sealed class ReviewAssignmentCommandValidator : AbstractValidator<ReviewAssignmentCommand>
{
    public ReviewAssignmentCommandValidator()
    {
        RuleFor(x => x.Request.Id).GreaterThan(0);
        RuleFor(x => x.Request.Action).IsInEnum();
        RuleFor(x => x.Request.RowVersion)
            .NotEmpty()
            .WithMessage("RowVersion is required for optimistic concurrency.");
    }
}
