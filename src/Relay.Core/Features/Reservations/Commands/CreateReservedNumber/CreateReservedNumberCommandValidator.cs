using FluentValidation;

namespace Relay.Core.Features.Reservations.Commands.CreateReservedNumber;

public class CreateReservedNumberCommandValidator : AbstractValidator<CreateReservedNumberCommand>
{
    public CreateReservedNumberCommandValidator()
    {
        RuleFor(x => x.Number)
            .InclusiveBetween((short)1, (short)999)
            .WithMessage("Number must be between 1 and 999");

        RuleFor(x => x.DepartmentId)
            .GreaterThan(0)
            .WithMessage("DepartmentId must be greater than 0");

        RuleFor(x => x.OwnerId)
            .NotEmpty()
            .WithMessage("OwnerId is required");

        RuleFor(x => x.Year)
            .GreaterThan(1900)
            .LessThanOrEqualTo(2100)
            .WithMessage("Year must be between 1900 and 2100");
    }
}
