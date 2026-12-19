using FluentValidation;

namespace Relay.Core.Features.Departments.Queries.SearchDepartments;

public class SearchDepartmentsQueryValidator : AbstractValidator<SearchDepartmentsQuery>
{
    public SearchDepartmentsQueryValidator()
    {
        RuleFor(x => x.Value).NotEmpty();
        RuleFor(x => x.AutoCompleteAmount).GreaterThan(0);
        RuleFor(x => x.UserGuid).NotEmpty();
    }
}
