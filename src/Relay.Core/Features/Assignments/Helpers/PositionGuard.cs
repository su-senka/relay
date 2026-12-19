using FluentValidation;
using FluentValidation.Results;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Validation;

namespace Relay.Core.Features.Assignments.Helpers;

/// <summary>
/// The position holder of an assignment: only at the top level, and only a function of the
/// assignment's own primary department. Failures are validation errors (400), as the form would say.
/// </summary>
public static class PositionGuard
{
    public const string Field = "Request.PositionId";

    // A spaced en dash, as the web's Detail writes it.
    public static string Label(Position function) => $"{function.Abbreviation} – {function.PositionName}";

    public static async Task<Position> LoadForAsync(
        IPositionsRepository functions, int functionId, bool isTopLevel, int primaryDepartmentId)
    {
        if (!isTopLevel)
            throw Invalid(AssignmentRules.PositionTopLevelOnly);

        var function = await functions.FindAsync(functionId)
            ?? throw Invalid(AssignmentRules.PositionNotFound);

        if (function.DepartmentId != primaryDepartmentId)
            throw Invalid(AssignmentRules.PositionOtherDepartment);

        return function;
    }

    private static ValidationException Invalid(string message) => new([new ValidationFailure(Field, message)]);
}
