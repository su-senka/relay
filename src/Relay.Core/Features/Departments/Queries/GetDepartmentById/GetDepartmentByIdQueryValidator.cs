using FluentValidation;

namespace Relay.Core.Features.Departments.Queries.GetDepartmentById;

public class GetDepartmentByIdQueryValidator : AbstractValidator<GetDepartmentByIdQuery>
{
    public GetDepartmentByIdQueryValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
    }
}
