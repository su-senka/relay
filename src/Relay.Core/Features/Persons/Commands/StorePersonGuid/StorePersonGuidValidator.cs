using FluentValidation;

namespace Relay.Core.Features.Persons.Commands.StorePersonGuid;

public class StorePersonGuidValidator : AbstractValidator<StorePersonGuidCommand>
{
    public StorePersonGuidValidator()
    {
        RuleFor(c => c.Guid)
            .NotEmpty().WithMessage("Guid is required")
            .Length(36).WithMessage("Guid must be in valid format");
    }
}
