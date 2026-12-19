using System.Linq.Expressions;
using Relay.Core.Domain.Entities;

namespace Relay.Core.Features.Assignments.Authorization;

public static class AssignmentVisibility
{
    public static Expression<Func<Assignment, bool>> InvolvedIn(Guid userGuid)
        => assignment => assignment.CreatedByGuid == userGuid
                      || assignment.ResponsibleGuid == userGuid
                      || assignment.AssignmentPeople.Any(p => p.PersonGuid == userGuid);
}
