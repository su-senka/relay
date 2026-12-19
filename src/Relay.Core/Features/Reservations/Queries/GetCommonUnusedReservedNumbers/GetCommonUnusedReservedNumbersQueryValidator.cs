using FluentValidation;

namespace Relay.Core.Features.Reservations.Queries.GetCommonUnusedReservedNumbers;

public class GetCommonUnusedReservedNumbersQueryValidator : AbstractValidator<GetCommonUnusedReservedNumbersQuery>
{
    public GetCommonUnusedReservedNumbersQueryValidator()
    {
        RuleFor(x => x.Year)
            .GreaterThan(1900)
            .LessThanOrEqualTo(2100)
            .WithMessage("Year must be between 1900 and 2100");

        RuleFor(x => x.DepartmentIds)
            .NotNull()
            .WithMessage("DepartmentIds cannot be null")
            .Must(ids => ids.Length > 0)
            .WithMessage("DepartmentIds must contain at least one department ID");
    }
}
