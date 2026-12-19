using FluentValidation;

namespace Relay.Core.Features.Assignments.Commands.CreateAssignment;

public class CreateAssignmentCommandValidator : AbstractValidator<CreateAssignmentCommand>
{
    public CreateAssignmentCommandValidator()
    {
        RuleFor(x => x.Request.Name)
            .NotEmpty()
            .WithMessage("Name is required");

        RuleFor(x => x.Request.Year)
            .GreaterThan(1900)
            .LessThanOrEqualTo(2100)
            .WithMessage("Year must be between 1900 and 2100");

        RuleFor(x => x.Request.Level)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Level must be greater than or equal to 0");

        RuleFor(x => x.UserGuid)
            .NotEmpty()
            .WithMessage("UserGuid is required");

        RuleFor(x => x.AllowBackdatedTaskDays)
            .GreaterThanOrEqualTo(0)
            .WithMessage("AllowBackdatedTaskDays must be greater than or equal to 0");

        RuleFor(x => x.Request.DateStarted)
            .Must((command, date) => date.Date >= DateTime.Today.AddDays(-command.AllowBackdatedTaskDays))
            .When(x => !x.IsAdmin)
            .WithMessage("Backdated task creation is not allowed for regular users.");

        RuleFor(x => x.Request.DateOfExpectedCompletion)
            .Must((command, date) => date.Date >= DateTime.Today.AddDays(-command.AllowBackdatedTaskDays))
            .When(x => !x.IsAdmin)
            .WithMessage("Backdated task creation is not allowed for regular users.");
    }
}
