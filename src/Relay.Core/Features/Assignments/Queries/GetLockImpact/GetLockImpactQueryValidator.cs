using FluentValidation;

namespace Relay.Core.Features.Assignments.Queries.GetLockImpact;

public sealed class GetLockImpactQueryValidator : AbstractValidator<GetLockImpactQuery>
{
    public GetLockImpactQueryValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
    }
}
