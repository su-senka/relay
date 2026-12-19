using FluentValidation;

namespace Relay.Core.Features.Departments.Queries.GetUsersDepartment;

public class GetUsersDepartmentQueryValidator : AbstractValidator<GetUsersDepartmentQuery>
{
    public GetUsersDepartmentQueryValidator()
    {
        RuleFor(x => x.UserGuid).NotEmpty();
    }
}
