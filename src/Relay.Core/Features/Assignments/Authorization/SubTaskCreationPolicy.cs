using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Models;

namespace Relay.Core.Features.Assignments.Authorization;

public static class SubTaskCreationPolicy
{
    public static (bool CanCreate, string Tooltip) Evaluate(AssignmentHierarchyNode db, Guid userId)
    {
        var isParentOngoing = db.ParentState is State.Ongoing || db.ParentId is null;
        var isOngoing = db.State is State.Ongoing;

        var isPartOfAssignment = db.AssignmentPeople.Any(a => a.PersonGuid == userId)
                                 || db.ResponsibleGuid == userId;

        var tooltip = "Create a sub-assignment";

        switch (isParentOngoing, isOngoing, isPartOfAssignment)
        {
            case (true, true, true):
                break;
            case (false, false, false):
                tooltip = "Cannot create a sub-assignment: you do not have permission";
                break;
            case (true, false, false):
                tooltip = "Cannot create a sub-assignment: you do not have permission";
                break;
            case (true, true, false):
                tooltip = "Cannot create a sub-assignment: you do not have permission";
                break;
            case (false, true, true):
                tooltip = "Cannot create a sub-assignment: the parent assignment is not ongoing";
                break;
            case (true, false, true):
                tooltip = "Cannot create a sub-assignment: the assignment is not ongoing";
                break;
        }

        var canBeEdited = isParentOngoing && isOngoing && isPartOfAssignment;

        return (canBeEdited, tooltip);
    }
}
