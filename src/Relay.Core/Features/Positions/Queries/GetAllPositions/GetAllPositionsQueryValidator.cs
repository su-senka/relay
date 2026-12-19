using FluentValidation;

namespace Relay.Core.Features.Positions.Queries.GetAllPositions;

public class GetAllPositionsQueryValidator : AbstractValidator<GetAllPositionsQuery>
{
    public GetAllPositionsQueryValidator()
    {
        RuleFor(x => x.DepartmentId).GreaterThan(0);
    }
}
