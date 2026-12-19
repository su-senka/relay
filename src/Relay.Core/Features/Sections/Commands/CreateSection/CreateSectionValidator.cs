using FluentValidation;

namespace Relay.Core.Features.Sections.Commands.CreateSection;

public class CreateSectionValidator : AbstractValidator<CreateSectionCommand>
{
    public CreateSectionValidator()
    {
        RuleFor(c => c.Name).NotEmpty().WithMessage("Name is required");
        RuleFor(c => c.DepartmentId).GreaterThan(0).WithMessage("DepartmentId must be greater than 0");
    }
}
