using FluentValidation;
using Microsoft.Extensions.Logging;
using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Messaging;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Extensions;
using Relay.Core.Features.Departments.Authorization;

namespace Relay.Core.Features.Persons.Commands.SetPersonDepartment;

// Department membership is managed in the app. A null department takes the person out of theirs.
public sealed record SetPersonDepartmentCommand(Guid PersonGuid, int? DepartmentId) : IRequest;

public sealed class SetPersonDepartmentCommandValidator : AbstractValidator<SetPersonDepartmentCommand>
{
    public SetPersonDepartmentCommandValidator()
    {
        RuleFor(x => x.PersonGuid).NotEmpty();
        RuleFor(x => x.DepartmentId).GreaterThan(0).When(x => x.DepartmentId is not null);
    }
}

// Super admins may move anyone anywhere. A department admin may add someone who is in no department
// yet to a department they administer, and take someone out of a department they administer.
public sealed class SetPersonDepartmentAuthorizer(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization,
    IUnitOfWork unitOfWork) : IAuthorizer<SetPersonDepartmentCommand>
{
    public async Task<AuthorizationResult> AuthorizeAsync(SetPersonDepartmentCommand request, CancellationToken cancellationToken)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true)
            return AuthorizationResult.Fail("Authentication required.");

        if (user.IsSuperAdmin())
            return AuthorizationResult.Success();

        var person = await unitOfWork.PeopleRepository.FindByGuidAsync(request.PersonGuid);
        var current = person?.DepartmentId;

        if (request.DepartmentId is int target)
        {
            if (current == target)
                return AuthorizationResult.Success();
            if (current is not null)
                return AuthorizationResult.Fail("This person is already in another department. Ask a super admin to move them.");
            return await departmentAuthorization.CanAdministerDepartmentAsync(target, user)
                ? AuthorizationResult.Success()
                : AuthorizationResult.Fail("You may only add people to a department you administer.");
        }

        if (current is null)
            return AuthorizationResult.Success();
        return await departmentAuthorization.CanAdministerDepartmentAsync(current.Value, user)
            ? AuthorizationResult.Success()
            : AuthorizationResult.Fail("You may only remove people from a department you administer.");
    }
}

public sealed class SetPersonDepartmentHandler(
    IUnitOfWork unitOfWork,
    IPersonSignInSync signInSync,
    ILogger<SetPersonDepartmentHandler> logger) : IRequestHandler<SetPersonDepartmentCommand>
{
    public async Task Handle(SetPersonDepartmentCommand request, CancellationToken cancellationToken)
    {
        if (request.DepartmentId is int id)
            _ = await unitOfWork.DepartmentRepository.GetByIdAsync(id);

        if (await unitOfWork.PeopleRepository.FindByGuidAsync(request.PersonGuid) is null)
            throw new KeyNotFoundException($"Person {request.PersonGuid} was not found.");

        var change = await unitOfWork.PeopleRepository.MoveToDepartmentAsync(request.PersonGuid, request.DepartmentId);
        if (!change.Moved)
            return;

        // The department claim is cached per person; drop it so their next request sees the change.
        signInSync.Forget(request.PersonGuid);
        logger.LogInformation(
            "Department of {PersonGuid} set: {OldDepartmentId} -> {NewDepartmentId}; admin of old department dropped: {AdminDropped}",
            request.PersonGuid, change.OldDepartmentId, request.DepartmentId, change.OldDepartmentAdminDropped);
    }
}
