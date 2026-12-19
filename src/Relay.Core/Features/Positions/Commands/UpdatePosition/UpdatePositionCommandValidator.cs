using FluentValidation;

namespace Relay.Core.Features.Positions.Commands.UpdatePosition;

public class UpdatePositionCommandValidator : AbstractValidator<UpdatePositionCommand>
{
    public UpdatePositionCommandValidator()
    {
        RuleFor(x => x.Id)
            .GreaterThan(0)
            .WithMessage("Id must be greater than 0");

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
    }
}
