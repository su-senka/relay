using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Messaging;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Departments.Authorization;

namespace Relay.Core.Features.Departments.Queries.ListDepartmentMembers;

public sealed record ListDepartmentMembersQuery(int DepartmentId) : IRequest<IReadOnlyList<DepartmentMemberResponse>>;

public sealed record DepartmentMemberResponse(string Guid, string DisplayName, string Email, bool IsAdmin);

public sealed class ListDepartmentMembersAuthorizer(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization) : IAuthorizer<ListDepartmentMembersQuery>
{
    public Task<AuthorizationResult> AuthorizeAsync(ListDepartmentMembersQuery request, CancellationToken cancellationToken)
        => DepartmentAdminGuard.AuthorizeAsync(currentUser, departmentAuthorization, request.DepartmentId, "see this department's members");
}

public sealed class ListDepartmentMembersHandler(IUnitOfWork unitOfWork, IPeopleDirectory directory)
    : IRequestHandler<ListDepartmentMembersQuery, IReadOnlyList<DepartmentMemberResponse>>
{
    public async Task<IReadOnlyList<DepartmentMemberResponse>> Handle(ListDepartmentMembersQuery request, CancellationToken cancellationToken)
    {
        var department = await unitOfWork.DepartmentRepository.GetByIdAsync(request.DepartmentId);
        var admins = department.Admins.Select(a => a.GUID).ToHashSet();

        var guids = await unitOfWork.PeopleRepository.GetGuidsByDepartmentAsync(request.DepartmentId);
        var people = await directory.GetPeopleAsync(guids);

        return people
            .Select(p => new DepartmentMemberResponse(p.Guid, p.DisplayName, p.Email, System.Guid.TryParse(p.Guid, out var g) && admins.Contains(g)))
            .OrderBy(p => p.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }
}
