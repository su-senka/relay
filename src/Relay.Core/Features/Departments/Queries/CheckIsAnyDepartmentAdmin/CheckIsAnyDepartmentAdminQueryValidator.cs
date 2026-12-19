using FluentValidation;

namespace Relay.Core.Features.Departments.Queries.CheckIsAnyDepartmentAdmin;

public class CheckIsAnyDepartmentAdminQueryValidator : AbstractValidator<CheckIsAnyDepartmentAdminQuery>
{
    public CheckIsAnyDepartmentAdminQueryValidator()
    {
        RuleFor(x => x.Guid).NotEmpty();
    }
}
