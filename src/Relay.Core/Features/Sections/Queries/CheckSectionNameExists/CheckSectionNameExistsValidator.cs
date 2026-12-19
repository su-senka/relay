using FluentValidation;

namespace Relay.Core.Features.Sections.Queries.CheckSectionNameExists;

public class CheckSectionNameExistsValidator : AbstractValidator<CheckSectionNameExistsQuery>
{
    public CheckSectionNameExistsValidator()
    {
        RuleFor(q => q.Name).NotEmpty().WithMessage("Name is required");
        RuleFor(q => q.DepartmentId).GreaterThan(0).WithMessage("DepartmentId must be greater than 0");
    }
}
