using FluentValidation;

namespace Relay.Core.Features.Categories.Queries.CheckCategoryNameExists;

public class CheckCategoryNameExistsQueryValidator : AbstractValidator<CheckCategoryNameExistsQuery>
{
    public CheckCategoryNameExistsQueryValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .WithMessage("Name is required")
            .MaximumLength(1000)
            .WithMessage("Name must not exceed 1000 characters");

        RuleFor(x => x.DepartmentId)
            .GreaterThan(0)
            .WithMessage("DepartmentId must be greater than 0");
    }
}
