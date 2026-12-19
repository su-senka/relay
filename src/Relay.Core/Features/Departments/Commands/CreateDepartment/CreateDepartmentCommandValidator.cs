using FluentValidation;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Departments.Commands.CreateDepartment;

public class CreateDepartmentCommandValidator : AbstractValidator<CreateDepartmentCommand>
{
    public CreateDepartmentCommandValidator(IUnitOfWork unitOfWork)
    {
        RuleFor(x => x.Code).GreaterThan(0);
        // A second department with a code makes every sign-in of that department fail in department sync (DATA-05).
        RuleFor(x => x.Code)
            .MustAsync(async (code, _) => await unitOfWork.DepartmentRepository.GetByDepartmentCodeAsync(code) is null)
            .WithMessage("A department with this number already exists.");
        RuleFor(x => x.DepartmentName).NotEmpty().Must(x => !string.IsNullOrWhiteSpace(x));
        RuleFor(x => x.Abbreviation).NotEmpty().Must(x => !string.IsNullOrWhiteSpace(x));
    }
}
