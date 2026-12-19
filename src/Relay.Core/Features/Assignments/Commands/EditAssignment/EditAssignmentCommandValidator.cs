using FluentValidation;
using Relay.Core.Features.Assignments.Contracts.Commands.EditAssignment;

namespace Relay.Core.Features.Assignments.Commands.EditAssignment;

public class EditAssignmentCommandValidator : AbstractValidator<EditAssignmentCommand>
{
    public EditAssignmentCommandValidator()
    {
        RuleFor(x => x.Request.Id)
            .GreaterThan(0)
            .WithMessage("Id must be greater than 0");

        RuleFor(x => x.Request.Name)
            .NotEmpty()
            .WithMessage("Name is required");

        RuleFor(x => x.UserGuid)
            .NotEmpty()
            .WithMessage("UserGuid is required");

        RuleFor(x => x.Request.PercentFinished)
            .Equal(100)
            .When(x => x.Request.State == (int)EditAssignmentStateRequest.Completed)
            .WithMessage("Completed assignments must have 100% progress");

        RuleFor(x => x.Request.Note)
            .MaximumLength(10000)
            .WithMessage("Note must not exceed 10000 characters");
    }
}
