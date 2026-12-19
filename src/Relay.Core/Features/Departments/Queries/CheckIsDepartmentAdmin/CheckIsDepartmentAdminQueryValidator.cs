using FluentValidation;

namespace Relay.Core.Features.Departments.Queries.CheckIsDepartmentAdmin;

public class CheckIsDepartmentAdminQueryValidator : AbstractValidator<CheckIsDepartmentAdminQuery>
{
    public CheckIsDepartmentAdminQueryValidator()
    {
        RuleFor(x => x.Guid).NotEmpty();
        RuleFor(x => x.DepartmentId).GreaterThan(0);
    }
}
