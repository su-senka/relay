using FluentValidation;

namespace Relay.Core.Features.Sections.Queries.GetAllSections;

public class GetAllSectionsValidator : AbstractValidator<GetAllSectionsQuery>
{
    public GetAllSectionsValidator()
    {
        RuleFor(q => q.DepartmentId).GreaterThan(0).WithMessage("DepartmentId must be greater than 0");
    }
}
