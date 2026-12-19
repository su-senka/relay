using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Positions.Commands.AddPosition;
using Relay.Core.Features.Positions.Commands.DeletePosition;
using Relay.Core.Features.Positions.Commands.UpdatePosition;
using Relay.Core.Features.Departments.Authorization;

namespace Relay.Core.Features.Positions.Authorization;

public sealed class AddPositionAuthorizer(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization) : IAuthorizer<AddPositionCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(AddPositionCommand request, CancellationToken cancellationToken)
        => DepartmentAdminGuard.AuthorizeAsync(currentUser, departmentAuthorization, request.DepartmentId, "manage this department's manager functions");
}

public sealed class UpdatePositionAuthorizer(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization,
    IUnitOfWork unitOfWork) : IAuthorizer<UpdatePositionCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(UpdatePositionCommand request, CancellationToken cancellationToken)
        => DepartmentAdminGuard.AuthorizeAsync(currentUser, departmentAuthorization,
            async () => (await unitOfWork.PositionsRepository.GetByIdWithIncludesAsync(request.Id)).DepartmentId,
            "manage this manager function");
}

public sealed class DeletePositionAuthorizer(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization,
    IUnitOfWork unitOfWork) : IAuthorizer<DeletePositionCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(DeletePositionCommand request, CancellationToken cancellationToken)
        => DepartmentAdminGuard.AuthorizeAsync(currentUser, departmentAuthorization,
            async () => (await unitOfWork.PositionsRepository.GetByIdWithIncludesAsync(request.Id)).DepartmentId,
            "manage this manager function");
}
