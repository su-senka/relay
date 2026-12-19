using FluentValidation;

namespace Relay.Core.Features.Attachments.Queries.GetAttachmentsByAssignment;

public class GetAttachmentsByAssignmentQueryValidator : AbstractValidator<GetAttachmentsByAssignmentQuery>
{
    public GetAttachmentsByAssignmentQueryValidator()
    {
        RuleFor(x => x.AssignmentId)
            .GreaterThan(0)
            .WithMessage("AssignmentId must be greater than 0");
    }
}
