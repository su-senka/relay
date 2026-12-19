using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;

namespace Relay.Core.Features.Assignments.Helpers;

/// <summary>
/// The direct sub-tasks whose Responsible is a given person, split by what the caller may change
///. Changing one is the inline Responsible edit, so it takes what that edit takes:
/// edit rights on the sub-task and the right to make the new person its Responsible.
/// </summary>
public sealed class ChildOwnerSelector(
    IUnitOfWork unitOfWork,
    ICurrentUserPrincipal currentUser,
    IAssignmentAuthorizationService authorization)
{
    public async Task<(IReadOnlyList<int> Changeable, int Skipped)> SelectAsync(int parentId, Guid fromGuid, Guid toGuid)
    {
        var ids = await unitOfWork.AssignmentRepository.GetChildIdsOwnedByAsync(parentId, fromGuid);
        var user = currentUser.Principal;
        var changeable = new List<int>();
        foreach (var id in ids)
        {
            if (user is not null
                && await authorization.CanEditAssignmentAsync(id, user)
                && await authorization.CanChangeResponsibleAsync(id, toGuid, user))
                changeable.Add(id);
        }

        return (changeable, ids.Count - changeable.Count);
    }
}
