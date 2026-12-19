using FluentValidation;

namespace Relay.Core.Features.Departments.Commands.RemoveAdminFromDepartment;

public class RemoveAdminFromDepartmentCommandValidator : AbstractValidator<RemoveAdminFromDepartmentCommand>
{
    public RemoveAdminFromDepartmentCommandValidator()
    {
        RuleFor(x => x.DepartmentId).GreaterThan(0);
        RuleFor(x => x.AdminGuid).NotEmpty();
    }
}
