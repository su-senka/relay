using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Reservations.Commands.CreateReservedNumber;
using Relay.Core.Features.Reservations.Commands.RemoveReservedNumber;
using Relay.Core.Features.Reservations.Commands.UpdateReservedNumber;
using Relay.Core.Features.Departments.Authorization;

namespace Relay.Core.Features.Reservations.Authorization;

public sealed class CreateReservedNumberAuthorizer(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization) : IAuthorizer<CreateReservedNumberCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(CreateReservedNumberCommand request, CancellationToken cancellationToken)
        => DepartmentAdminGuard.AuthorizeAsync(currentUser, departmentAuthorization, request.DepartmentId, "manage this department's reserved numbers");
}

public sealed class RemoveReservedNumberAuthorizer(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization,
    IUnitOfWork unitOfWork) : IAuthorizer<RemoveReservedNumberCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(RemoveReservedNumberCommand request, CancellationToken cancellationToken)
        => DepartmentAdminGuard.AuthorizeAsync(currentUser, departmentAuthorization,
            async () => (await unitOfWork.ReservationsRepository.GetReservationByGuidAsync(request.Guid)).DepartmentId,
            "manage this reserved number");
}

public sealed class UpdateReservedNumberAuthorizer(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization,
    IUnitOfWork unitOfWork) : IAuthorizer<UpdateReservedNumberCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(UpdateReservedNumberCommand request, CancellationToken cancellationToken)
        => DepartmentAdminGuard.AuthorizeAsync(currentUser, departmentAuthorization,
            async () => (await unitOfWork.ReservationsRepository.GetReservationByGuidAsync(request.Guid)).DepartmentId,
            "manage this reserved number");
}
