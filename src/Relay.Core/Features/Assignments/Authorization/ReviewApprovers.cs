using System.Linq.Expressions;
using Relay.Core.Domain.Entities;

namespace Relay.Core.Features.Assignments.Authorization;

/// <summary>
/// Who may approve an assignment in review. Top level: the creator and the current holder of the
/// position holder function, and that holder's deputy. Below it: the Responsible (<see cref="ResponsibleGuid"/>)
/// and the Responsible's deputy. App admins and admins of
/// the primary department are judged separately.
/// </summary>
public sealed record ReviewApprovers(
    Guid ResponsibleGuid,
    Guid CreatedByGuid = default,
    bool IsTopLevel = false,
    Guid? FunctionHolderGuid = null,
    Guid? ResponsibleDeputyGuid = null,
    Guid? FunctionHolderDeputyGuid = null)
{
    /// <summary>The people, not admins, who may approve; also who hears that it is in review.</summary>
    public IEnumerable<Guid> People()
    {
        var people = IsTopLevel
            ? new[] { CreatedByGuid, FunctionHolderGuid, FunctionHolderDeputyGuid }
            : new[] { ResponsibleGuid, ResponsibleDeputyGuid };
        return people.OfType<Guid>().Where(g => g != Guid.Empty).Distinct();
    }

    /// <summary>
    /// <see cref="People"/> as a query: the tasks <paramref name="guid"/> is named to approve. Keep the two in step;
    /// <c>MyWorkTests</c> checks each kind of approver against <see cref="People"/>.
    /// </summary>
    public static Expression<Func<Assignment, bool>> NamedApprover(Guid guid)
        => a => a.ParentId == null
            ? a.CreatedByGuid == guid
              || (a.Position != null && (a.Position.ManagerGuid == guid || a.Position.Manager.DeputyGuid == guid))
            : a.ResponsibleGuid == guid || a.Responsible.DeputyGuid == guid;
}
