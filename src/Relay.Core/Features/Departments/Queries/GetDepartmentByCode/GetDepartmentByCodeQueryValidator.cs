using FluentValidation;

namespace Relay.Core.Features.Departments.Queries.GetDepartmentByCode;

public class GetDepartmentByCodeQueryValidator : AbstractValidator<GetDepartmentByCodeQuery>
{
    public GetDepartmentByCodeQueryValidator()
    {
        RuleFor(x => x.DepartmentCode).GreaterThan(0);
    }
}
