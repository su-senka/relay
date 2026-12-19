using FluentValidation;

namespace Relay.Core.Features.Sections.Commands.UpdateSection;

public class UpdateSectionValidator : AbstractValidator<UpdateSectionCommand>
{
    public UpdateSectionValidator()
    {
        RuleFor(c => c.Id).GreaterThan(0).WithMessage("Id must be greater than 0");
        RuleFor(c => c.Name).NotEmpty().WithMessage("Name is required");
    }
}
