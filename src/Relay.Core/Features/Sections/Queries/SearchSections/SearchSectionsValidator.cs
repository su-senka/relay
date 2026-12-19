using FluentValidation;

namespace Relay.Core.Features.Sections.Queries.SearchSections;

public class SearchSectionsValidator : AbstractValidator<SearchSectionsQuery>
{
    public SearchSectionsValidator()
    {
        RuleFor(q => q.SearchString).NotEmpty().WithMessage("SearchString is required");
        RuleFor(q => q.DepartmentId).GreaterThan(0).WithMessage("DepartmentId must be greater than 0");
        RuleFor(q => q.MaxResults).GreaterThan(0).WithMessage("MaxResults must be greater than 0");
    }
}
