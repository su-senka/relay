using FluentValidation;

namespace Relay.Core.Features.Tags.Queries.SearchTagsByName;

public class SearchTagsByNameQueryValidator : AbstractValidator<SearchTagsByNameQuery>
{
    public SearchTagsByNameQueryValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .WithMessage("Name is required")
            .MaximumLength(200)
            .WithMessage("Name must not exceed 200 characters")
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithMessage("Name must not be empty or whitespace");
    }
}
