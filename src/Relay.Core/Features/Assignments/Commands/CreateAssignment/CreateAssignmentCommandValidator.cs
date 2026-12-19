using FluentValidation;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Validation;

namespace Relay.Core.Features.Assignments.Commands.CreateAssignment;

public class CreateAssignmentCommandValidator : AbstractValidator<CreateAssignmentCommand>
{
    public CreateAssignmentCommandValidator(IUnitOfWork unitOfWork, IAssignmentVisibilityResolver visibility)
    {
        RuleFor(x => x.Request.Name)
            .NotEmpty().WithMessage(AssignmentRules.NameRequired)
            .MaximumLength(AssignmentRules.NameMaxLength).WithMessage(AssignmentRules.NameTooLong);

        RuleFor(x => x.Request.Year)
            .GreaterThan(1900)
            .LessThanOrEqualTo(2100)
            .WithMessage("The year must be between 1901 and 2100.");

        RuleFor(x => x.UserGuid)
            .NotEmpty()
            .WithMessage("UserGuid is required");

        RuleFor(x => x.AllowBackdatedTaskDays)
            .GreaterThanOrEqualTo(0)
            .WithMessage("AllowBackdatedTaskDays must be greater than or equal to 0");

        RuleFor(x => x.Request.SolverGuids)
            .NotEmpty().WithMessage(AssignmentRules.SolverRequired)
            .Must(s => AssignmentRules.DistinctGuids(s).Count <= 1).WithMessage(AssignmentRules.SolverOnlyOne);
        RuleFor(x => x.Request.SectionIds).NotEmpty().WithMessage(AssignmentRules.SectionRequired);
        RuleFor(x => x.Request.DateStarted).NotEqual(default(DateTime)).WithMessage(AssignmentRules.StartRequired);
        RuleFor(x => x.Request.DateOfExpectedCompletion).NotEqual(default(DateTime)).WithMessage(AssignmentRules.DueRequired);
        RuleFor(x => x.Request.PercentFinished).InclusiveBetween(0, 100).WithMessage(AssignmentRules.PercentRange);

        RuleFor(x => x.Request.DateOfExpectedCompletion)
            .Must((command, due) => due.Date >= command.Request.DateStarted.Date)
            .When(x => x.Request.DateOfExpectedCompletion != default)
            .WithMessage(AssignmentRules.DueBeforeStart);

        RuleFor(x => x.Request)
            .Must(r => AssignmentRules.AreGuids(
                r.SolverGuids.Concat(r.CoworkersGuids).Concat(r.InformedGuids)
                    .Concat(string.IsNullOrWhiteSpace(r.ResponsibleGuid) ? [] : [r.ResponsibleGuid])))
            .WithMessage(AssignmentRules.InvalidPerson)
            .Must(r => AssignmentRules.RolesAreDisjoint(r.SolverGuids, r.CoworkersGuids, r.InformedGuids))
            .WithMessage(AssignmentRules.OneRolePerPerson);

        RuleFor(x => x.Request.DateStarted)
            .Must((command, date) => date.Date >= DateTime.Today.AddDays(-command.AllowBackdatedTaskDays))
            .When(x => !x.IsAdmin)
            .WithMessage(x => AssignmentRules.Backdated(DateTime.Today.AddDays(-x.AllowBackdatedTaskDays)));

        RuleFor(x => x.Request.DateOfExpectedCompletion)
            .Must((command, date) => date.Date >= DateTime.Today.AddDays(-command.AllowBackdatedTaskDays))
            .When(x => !x.IsAdmin && x.Request.DateOfExpectedCompletion != default)
            .WithMessage(x => AssignmentRules.Backdated(DateTime.Today.AddDays(-x.AllowBackdatedTaskDays)));

        // A sub-assignment stays inside its parent's dates.
        RuleFor(x => x.Request)
            .CustomAsync(async (request, context, _) =>
            {
                if (request.ParentId is not int parentId)
                    return;

                var parent = await unitOfWork.AssignmentRepository.GetScheduleAsync(parentId);
                // A parent the caller cannot open answers like a missing one (SEC-12): no dates, no departments.
                if (parent is null || !await visibility.IsVisibleAsync(parentId))
                {
                    context.AddFailure("Request.ParentId", "The parent task doesn't exist.");
                    return;
                }

                if (request.DateOfExpectedCompletion != default
                    && request.DateOfExpectedCompletion.Date > parent.DateOfExpectedCompletion.Date)
                    context.AddFailure("Request.DateOfExpectedCompletion", AssignmentRules.DueAfterParent(parent.DateOfExpectedCompletion));

                if (request.DateStarted.Date < parent.DateStarted.Date)
                    context.AddFailure("Request.DateStarted", AssignmentRules.StartBeforeParent(parent.DateStarted));
            });

        // Numbering and sections follow where the task lives: a
        // reservation is the primary department's own (the other departments are only shared with), and every
        // section belongs to one of the task's departments.
        RuleFor(x => x)
            .CustomAsync(async (command, context, _) =>
            {
                var request = command.Request;
                if (request.ParentId is int hiddenParent && !await visibility.IsVisibleAsync(hiddenParent))
                    return; // the parent rule above has already failed; say nothing about its departments (SEC-12)

                var primaryDepartmentId = await PrimaryDepartmentIdAsync(unitOfWork, command);

                if (!string.IsNullOrWhiteSpace(request.ReservedNumberGuid))
                {
                    if (request.ParentId is not null)
                        context.AddFailure("Request.ReservedNumberGuid", AssignmentRules.ReservationForSubtask);
                    else if (!Guid.TryParse(request.ReservedNumberGuid, out var guid)
                        || await unitOfWork.ReservationsRepository.FindByGuidAsync(guid) is not { } reservation)
                        context.AddFailure("Request.ReservedNumberGuid", AssignmentRules.ReservationMissing);
                    else if (reservation.AssignmentId is not null)
                        context.AddFailure("Request.ReservedNumberGuid", AssignmentRules.ReservationUsed);
                    else if (primaryDepartmentId is int departmentId && (reservation.DepartmentId != departmentId || reservation.Year != request.Year))
                        context.AddFailure("Request.ReservedNumberGuid", AssignmentRules.ReservationElsewhere);
                }

                if (primaryDepartmentId is not int primary)
                    return;

                var allowed = new HashSet<int>(request.DepartmentIds) { primary };
                if (request.ParentId is int parentId)
                    allowed.UnionWith(await unitOfWork.AssignmentRepository.GetAllDepartmentIdsAsync(parentId));

                if (request.SectionIds.Count > 0)
                {
                    var sectionDepartments = await unitOfWork.SectionsRepository.GetDepartmentIdsAsync(request.SectionIds);
                    if (request.SectionIds.Any(id => !sectionDepartments.ContainsKey(id)))
                        context.AddFailure("Request.SectionIds", AssignmentRules.SectionMissing);
                    else if (sectionDepartments.Values.Any(departmentId => !allowed.Contains(departmentId)))
                        context.AddFailure("Request.SectionIds", AssignmentRules.SectionOutsideDepartments);
                }

                if (request.CategoryId is int categoryId)
                {
                    if (await unitOfWork.CategoriesRepository.GetDepartmentIdAsync(categoryId) is not int categoryDepartment)
                        context.AddFailure("Request.CategoryId", AssignmentRules.CategoryMissing);
                    else if (!allowed.Contains(categoryDepartment))
                        context.AddFailure("Request.CategoryId", AssignmentRules.CategoryOutsideDepartments);
                }
            });
    }

    /// <summary>Where the task will live: the parent's department, or the creator's. Null when not known yet
    /// (the handler then refuses with its own message).</summary>
    private static async Task<int?> PrimaryDepartmentIdAsync(IUnitOfWork unitOfWork, CreateAssignmentCommand command)
    {
        if (command.Request.ParentId is int parentId)
            return await unitOfWork.AssignmentRepository.GetDepartmentIdAsync(parentId);

        if (!Guid.TryParse(command.UserGuid, out var creator))
            return null;

        try
        {
            return (await unitOfWork.PeopleRepository.GetByGuidWithDepartmentAsync(creator)).DepartmentId;
        }
        catch (KeyNotFoundException)
        {
            return null;
        }
    }
}
