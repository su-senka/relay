using FluentValidation;

namespace Relay.Core.Features.Assignments.Commands.ChangeAssignmentSharing;

public sealed class ChangeAssignmentSharingCommandValidator : AbstractValidator<ChangeAssignmentSharingCommand>
{
    public ChangeAssignmentSharingCommandValidator()
    {
        RuleFor(x => x.Request.AssignmentId).GreaterThan(0);
        RuleFor(x => x.Request.DepartmentId).GreaterThan(0);
        RuleFor(x => x.Request.RowVersion).NotEmpty();
        RuleFor(x => x.UserGuid).NotEmpty();
    }
}
