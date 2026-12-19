using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Categories.Commands.AddCategory;
using Relay.Core.Features.Categories.Commands.DeleteCategory;
using Relay.Core.Features.Categories.Commands.UpdateCategory;
using Relay.Core.Features.Departments.Authorization;

namespace Relay.Core.Features.Categories.Authorization;

public sealed class AddCategoryAuthorizer(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization) : IAuthorizer<AddCategoryCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(AddCategoryCommand request, CancellationToken cancellationToken)
        => DepartmentAdminGuard.AuthorizeAsync(currentUser, departmentAuthorization, request.DepartmentId, "manage this department's categories");
}

public sealed class UpdateCategoryAuthorizer(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization,
    IUnitOfWork unitOfWork) : IAuthorizer<UpdateCategoryCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(UpdateCategoryCommand request, CancellationToken cancellationToken)
        => DepartmentAdminGuard.AuthorizeAsync(currentUser, departmentAuthorization,
            async () => (await unitOfWork.CategoriesRepository.GetByIdAsync(request.Id)).DepartmentId,
            "manage this department's categories");
}

public sealed class DeleteCategoryAuthorizer(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization,
    IUnitOfWork unitOfWork) : IAuthorizer<DeleteCategoryCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(DeleteCategoryCommand request, CancellationToken cancellationToken)
        => DepartmentAdminGuard.AuthorizeAsync(currentUser, departmentAuthorization,
            async () => (await unitOfWork.CategoriesRepository.GetByIdAsync(request.Id)).DepartmentId,
            "manage this department's categories");
}
