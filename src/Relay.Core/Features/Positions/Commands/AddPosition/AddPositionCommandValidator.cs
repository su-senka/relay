using FluentValidation;

namespace Relay.Core.Features.Positions.Commands.AddPosition;

public class AddPositionCommandValidator : AbstractValidator<AddPositionCommand>
{
    public AddPositionCommandValidator()
    {
        RuleFor(x => x.Abbreviation)
            .NotEmpty()
            .WithMessage("Abbreviation is required")
            .Must(a => !string.IsNullOrWhiteSpace(a))
            .WithMessage("Abbreviation must not be whitespace");

        RuleFor(x => x.PositionName)
            .NotEmpty()
            .WithMessage("PositionName is required")
            .Must(f => !string.IsNullOrWhiteSpace(f))
            .WithMessage("PositionName must not be whitespace");

        RuleFor(x => x.ManagerGuid)
            .NotEmpty()
            .WithMessage("ManagerGuid is required");

        RuleFor(x => x.DepartmentId)
            .GreaterThan(0)
            .WithMessage("DepartmentId must be greater than 0");
    }
}
