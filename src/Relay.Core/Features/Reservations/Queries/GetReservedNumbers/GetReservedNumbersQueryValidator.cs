using FluentValidation;

namespace Relay.Core.Features.Reservations.Queries.GetReservedNumbers;

public class GetReservedNumbersQueryValidator : AbstractValidator<GetReservedNumbersQuery>
{
    public GetReservedNumbersQueryValidator()
    {
        RuleFor(x => x.DepartmentId)
            .GreaterThan(0)
            .WithMessage("DepartmentId must be greater than 0");

        RuleFor(x => x.Year)
            .GreaterThan(1900)
            .LessThanOrEqualTo(2100)
            .WithMessage("Year must be between 1900 and 2100");
    }
}
