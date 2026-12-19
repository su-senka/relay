using FluentValidation;

namespace Relay.Core.Features.Assignments.Commands.ChangeAssignmentLock;

public sealed class ChangeAssignmentLockCommandValidator : AbstractValidator<ChangeAssignmentLockCommand>
{
    public ChangeAssignmentLockCommandValidator()
    {
        RuleFor(x => x.Request.AssignmentId).GreaterThan(0);
        RuleFor(x => x.Request.RowVersion).NotEmpty();
        RuleFor(x => x.Request.Action).IsInEnum();
        RuleFor(x => x.UserGuid).NotEmpty();
    }
}
