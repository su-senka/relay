using FluentValidation;

namespace Relay.Core.Features.Attachments.Queries.CheckAttachmentExists;

public class CheckAttachmentExistsQueryValidator : AbstractValidator<CheckAttachmentExistsQuery>
{
    public CheckAttachmentExistsQueryValidator()
    {
        RuleFor(x => x.AssignmentId)
            .GreaterThan(0)
            .WithMessage("AssignmentId must be greater than 0");

        RuleFor(x => x.Name)
            .NotEmpty()
            .WithMessage("Name is required")
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithMessage("Name must not be empty or whitespace");
    }
}
