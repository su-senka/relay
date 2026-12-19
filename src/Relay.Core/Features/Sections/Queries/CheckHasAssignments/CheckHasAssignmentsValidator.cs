using FluentValidation;

namespace Relay.Core.Features.Sections.Queries.CheckHasAssignments;

public class CheckHasAssignmentsValidator : AbstractValidator<CheckHasAssignmentsQuery>
{
    public CheckHasAssignmentsValidator()
    {
        RuleFor(q => q.Id).GreaterThan(0).WithMessage("Id must be greater than 0");
    }
}
