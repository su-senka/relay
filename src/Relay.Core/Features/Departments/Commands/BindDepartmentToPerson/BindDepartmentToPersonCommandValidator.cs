using FluentValidation;

namespace Relay.Core.Features.Departments.Commands.BindDepartmentToPerson;

public class BindDepartmentToPersonCommandValidator : AbstractValidator<BindDepartmentToPersonCommand>
{
    public BindDepartmentToPersonCommandValidator()
    {
        RuleFor(x => x.PersonGuid).NotEmpty();
        RuleFor(x => x.DepartmentId).GreaterThan(0);
    }
}
