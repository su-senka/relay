using FluentValidation;

namespace Relay.Core.Features.Departments.Commands.CreateDepartment;

public class CreateDepartmentCommandValidator : AbstractValidator<CreateDepartmentCommand>
{
    public CreateDepartmentCommandValidator()
    {
        RuleFor(x => x.Code).GreaterThan(0);
        RuleFor(x => x.DepartmentName).NotEmpty().Must(x => !string.IsNullOrWhiteSpace(x));
        RuleFor(x => x.Abbreviation).NotEmpty().Must(x => !string.IsNullOrWhiteSpace(x));
    }
}
