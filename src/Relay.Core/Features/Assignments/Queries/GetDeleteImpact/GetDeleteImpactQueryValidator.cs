using FluentValidation;

namespace Relay.Core.Features.Assignments.Queries.GetDeleteImpact;

public sealed class GetDeleteImpactQueryValidator : AbstractValidator<GetDeleteImpactQuery>
{
    public const int MaxIds = 500;

    public GetDeleteImpactQueryValidator()
    {
        RuleFor(x => x.Ids)
            .NotNull()
            .Must(ids => ids is { Count: >= 1 and <= MaxIds })
            .WithMessage($"Give 1 to {MaxIds} tasks.");
        RuleForEach(x => x.Ids).GreaterThan(0);
    }
}
