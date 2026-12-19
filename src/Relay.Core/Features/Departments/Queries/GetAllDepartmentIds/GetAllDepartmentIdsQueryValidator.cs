using FluentValidation;

namespace Relay.Core.Features.Departments.Queries.GetAllDepartmentIds;

public class GetAllDepartmentIdsQueryValidator : AbstractValidator<GetAllDepartmentIdsQuery>
{
    public GetAllDepartmentIdsQueryValidator()
    {
        RuleFor(x => x.Filter).NotNull();
    }
}
