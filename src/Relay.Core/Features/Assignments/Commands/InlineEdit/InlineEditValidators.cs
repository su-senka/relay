using FluentValidation;
using Relay.Core.Features.Assignments.Validation;

namespace Relay.Core.Features.Assignments.Commands.InlineEdit;

/// <summary>What can be judged from the request alone; rules that need the task are the handler's.</summary>
public sealed class PatchAssignmentCommandValidator : AbstractValidator<PatchAssignmentCommand>
{
    public PatchAssignmentCommandValidator()
    {
        RuleFor(x => x.Request.Name!.To)
            .NotEmpty().WithMessage(AssignmentRules.NameRequired)
            .Must(n => n.Trim().Length > 0).WithMessage(AssignmentRules.NameRequired)
            .MaximumLength(AssignmentRules.NameMaxLength).WithMessage(AssignmentRules.NameTooLong)
            .OverridePropertyName("name")
            .When(x => x.Request.Name is not null);

        RuleFor(x => x.Request.Note)
            .MaximumLength(10000).WithMessage("The note can be at most 10,000 characters.");
    }
}

public sealed class AddAssignmentPersonCommandValidator : AbstractValidator<AddAssignmentPersonCommand>
{
    public AddAssignmentPersonCommandValidator()
        => RuleFor(x => x.PersonGuid).NotEqual(Guid.Empty).WithMessage(AssignmentRules.InvalidPerson);
}

public sealed class SetAssignmentSolverCommandValidator : AbstractValidator<SetAssignmentSolverCommand>
{
    public SetAssignmentSolverCommandValidator()
        => RuleFor(x => x.PersonGuid).NotEqual(Guid.Empty).WithMessage(AssignmentRules.InvalidPerson);
}
