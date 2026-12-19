using FluentValidation;

namespace Relay.Core.Features.Sections.Queries.CountSections;

public class CountSectionsValidator : AbstractValidator<CountSectionsQuery>
{
    public CountSectionsValidator()
    {
        RuleFor(q => q.DepartmentId).GreaterThan(0).WithMessage("DepartmentId must be greater than 0");
    }
}
