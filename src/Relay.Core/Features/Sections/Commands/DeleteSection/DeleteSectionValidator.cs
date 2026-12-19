using FluentValidation;

namespace Relay.Core.Features.Sections.Commands.DeleteSection;

public class DeleteSectionValidator : AbstractValidator<DeleteSectionCommand>
{
    public DeleteSectionValidator()
    {
        RuleFor(c => c.Id).GreaterThan(0).WithMessage("Id must be greater than 0");
    }
}
