using FluentValidation;

namespace Relay.Core.Features.Reservations.Commands.RemoveReservedNumber;

public class RemoveReservedNumberCommandValidator : AbstractValidator<RemoveReservedNumberCommand>
{
    public RemoveReservedNumberCommandValidator()
    {
        RuleFor(x => x.Guid)
            .NotEmpty()
            .WithMessage("Guid is required");
    }
}
