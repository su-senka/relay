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

        var tooltip = "Create sub-task";

        switch (isParentOngoing, isOngoing, isPartOfAssignment)
        {
            case (true, true, true):
                break;
            case (false, false, false):
                tooltip = "Can't create a sub-task: you don't have permission";
                break;
            case (true, false, false):
                tooltip = "Can't create a sub-task: you don't have permission";
                break;
            case (true, true, false):
                tooltip = "Can't create a sub-task: you don't have permission";
                break;
            case (false, true, true):
                tooltip = "Can't create a sub-task: the parent task isn't Ongoing";
                break;
            case (true, false, true):
                tooltip = "Can't create a sub-task: the task isn't Ongoing";
                break;
        }

        var canBeEdited = isParentOngoing && isOngoing && isPartOfAssignment;

        return (canBeEdited, tooltip);
    }
}
