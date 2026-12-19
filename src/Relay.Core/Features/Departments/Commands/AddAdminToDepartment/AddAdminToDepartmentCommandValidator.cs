using FluentValidation;

namespace Relay.Core.Features.Departments.Commands.AddAdminToDepartment;

public class AddAdminToDepartmentCommandValidator : AbstractValidator<AddAdminToDepartmentCommand>
{
    public AddAdminToDepartmentCommandValidator()
    {
        RuleFor(x => x.PersonGuid).NotEmpty();
        RuleFor(x => x.DepartmentId).GreaterThan(0);
    }
}
