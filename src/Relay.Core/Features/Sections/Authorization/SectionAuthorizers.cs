using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Sections.Commands.CreateSection;
using Relay.Core.Features.Sections.Commands.DeleteSection;
using Relay.Core.Features.Sections.Commands.UpdateSection;
using Relay.Core.Features.Departments.Authorization;

namespace Relay.Core.Features.Sections.Authorization;

public sealed class CreateSectionAuthorizer(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization) : IAuthorizer<CreateSectionCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(CreateSectionCommand request, CancellationToken cancellationToken)
        => DepartmentAdminGuard.AuthorizeAsync(currentUser, departmentAuthorization, request.DepartmentId, "manage this department's sections");
}

public sealed class UpdateSectionAuthorizer(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization,
    IUnitOfWork unitOfWork) : IAuthorizer<UpdateSectionCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(UpdateSectionCommand request, CancellationToken cancellationToken)
        => DepartmentAdminGuard.AuthorizeAsync(currentUser, departmentAuthorization,
            async () => (await unitOfWork.SectionsRepository.GetByIdAsync(request.Id)).DepartmentId,
            "manage this section");
}

public sealed class DeleteSectionAuthorizer(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization,
    IUnitOfWork unitOfWork) : IAuthorizer<DeleteSectionCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(DeleteSectionCommand request, CancellationToken cancellationToken)
        => DepartmentAdminGuard.AuthorizeAsync(currentUser, departmentAuthorization,
            async () => (await unitOfWork.SectionsRepository.GetByIdAsync(request.Id)).DepartmentId,
            "manage this section");
}
