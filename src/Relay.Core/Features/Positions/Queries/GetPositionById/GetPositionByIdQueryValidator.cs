using FluentValidation;

namespace Relay.Core.Features.Positions.Queries.GetPositionById;

public class GetPositionByIdQueryValidator : AbstractValidator<GetPositionByIdQuery>
{
    public GetPositionByIdQueryValidator()
    {
        RuleFor(x => x.FunctionId).GreaterThan(0);
    }
}
