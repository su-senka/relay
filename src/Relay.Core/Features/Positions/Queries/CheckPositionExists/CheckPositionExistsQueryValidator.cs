using FluentValidation;

namespace Relay.Core.Features.Positions.Queries.CheckPositionExists;

public class CheckPositionExistsQueryValidator : AbstractValidator<CheckPositionExistsQuery>
{
    public CheckPositionExistsQueryValidator()
    {
        RuleFor(x => x.Abbreviation).NotEmpty().Must(x => !string.IsNullOrWhiteSpace(x));
        RuleFor(x => x.DepartmentId).GreaterThan(0);
    }
}
