using FluentValidation;

namespace Relay.Core.Features.Assignments.Queries.GetAssignmentById;

public class GetAssignmentByIdQueryValidator : AbstractValidator<GetAssignmentByIdQuery>
{
    public GetAssignmentByIdQueryValidator()
    {
        RuleFor(x => x.Id)
            .GreaterThan(0)
            .WithMessage("Id must be greater than 0");
    }
}
