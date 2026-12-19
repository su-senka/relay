using FluentValidation;

namespace Relay.Core.Features.Assignments.Queries.SearchPrimaryByCode;

public sealed class SearchPrimaryByCodeQueryValidator : AbstractValidator<SearchPrimaryByCodeQuery>
{
    public const int MaxAmount = 50;

    public SearchPrimaryByCodeQueryValidator()
    {
        RuleFor(x => x.SearchString)
            .Must(s => s is not null && s.Replace(" ", "").Length >= 2)
            .WithMessage("Type at least 2 characters.");
        RuleFor(x => x.Amount).InclusiveBetween(1, MaxAmount).WithMessage("Invalid number of results.");
    }
}
