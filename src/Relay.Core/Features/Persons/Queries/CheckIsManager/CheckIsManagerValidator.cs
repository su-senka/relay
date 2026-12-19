using FluentValidation;

namespace Relay.Core.Features.Persons.Queries.CheckIsManager;

public class CheckIsManagerValidator : AbstractValidator<CheckIsManagerQuery>
{
    public CheckIsManagerValidator()
    {
        RuleFor(q => q.DepartmentId)
            .GreaterThan(0).WithMessage("DepartmentId must be greater than 0");

        RuleFor(q => q.UserGuid)
            .NotEmpty().WithMessage("UserGuid is required");
    }
}
