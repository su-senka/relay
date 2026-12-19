using FluentValidation;

namespace Relay.Core.Features.Persons.Queries.SearchPeople;

public class SearchPeopleValidator : AbstractValidator<SearchPeopleQuery>
{
    public SearchPeopleValidator()
    {
        RuleFor(q => q.SearchString)
            .NotEmpty().WithMessage("Search string is required")
            .MaximumLength(255).WithMessage("Search string cannot exceed 255 characters");

        RuleFor(q => q.MaxResults)
            .GreaterThan(0).WithMessage("MaxResults must be greater than 0");

        RuleFor(q => q.PrimaryLocality)
            .GreaterThanOrEqualTo(0).WithMessage("PrimaryLocality must be >= 0");
    }
}
