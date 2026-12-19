using System.Security.Claims;
using NSubstitute;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Common.Security;
using Relay.Core.Features.Categories.Authorization;
using Relay.Core.Features.Categories.Commands.AddCategory;
using Relay.Core.Features.Categories.Commands.UpdateCategory;
using Relay.Core.Features.Sections.Authorization;
using Relay.Core.Features.Sections.Commands.UpdateSection;
using Relay.Core.Features.Comments.Authorization;
using Relay.Core.Features.Comments.Commands.AddComment;
using Relay.Core.Features.Comments.Commands.RemoveComment;
using Relay.Core.Features.Departments.Authorization;
using Relay.Core.Features.Departments.Commands.AddAdminToDepartment;
using Relay.Core.Features.Departments.Commands.CreateDepartment;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Persistence.Repositories;

namespace Relay.Unit.Authorization;

public sealed class DepartmentAdminAuthorizerTests
{
    private static ClaimsPrincipal Authenticated() => new(new ClaimsIdentity(authenticationType: "test"));

    private static ICurrentUserPrincipal PrincipalOf(ClaimsPrincipal? user)
    {
        var p = Substitute.For<ICurrentUserPrincipal>();
        p.Principal.Returns(user);
        return p;
    }

    [Fact]
    public async Task CreateDepartment_RequiresSuperAdmin_DeniedForNonSuperAdmin()
    {
        var sut = new CreateDepartmentAuthorizer(PrincipalOf(Authenticated()));

        var result = await sut.AuthorizeAsync(new CreateDepartmentCommand(10, "Department", "U"), CancellationToken.None);

        result.IsAuthorized.ShouldBeFalse();
    }

    [Fact]
    public async Task AddAdminToDepartment_Allowed_WhenDepartmentAuthorizationServiceAllows()
    {
        var user = Authenticated();
        var departmentAuth = Substitute.For<IDepartmentAuthorizationService>();
        departmentAuth.CanAdministerDepartmentAsync(7, user).Returns(true);
        var sut = new AddAdminToDepartmentAuthorizer(PrincipalOf(user), departmentAuth);

        var result = await sut.AuthorizeAsync(new AddAdminToDepartmentCommand("guid", 7), CancellationToken.None);

        result.IsAuthorized.ShouldBeTrue();
    }

    [Fact]
    public async Task AddAdminToDepartment_Denied_WhenDepartmentAuthorizationServiceDenies()
    {
        var user = Authenticated();
        var departmentAuth = Substitute.For<IDepartmentAuthorizationService>();
        departmentAuth.CanAdministerDepartmentAsync(7, user).Returns(false);
        var sut = new AddAdminToDepartmentAuthorizer(PrincipalOf(user), departmentAuth);

        var result = await sut.AuthorizeAsync(new AddAdminToDepartmentCommand("guid", 7), CancellationToken.None);

        result.IsAuthorized.ShouldBeFalse();
    }

    [Fact]
    public async Task AddCategory_DelegatesToTargetDepartment()
    {
        var user = Authenticated();
        var departmentAuth = Substitute.For<IDepartmentAuthorizationService>();
        departmentAuth.CanAdministerDepartmentAsync(3, user).Returns(true);
        var sut = new AddCategoryAuthorizer(PrincipalOf(user), departmentAuth);

        var result = await sut.AuthorizeAsync(new AddCategoryCommand("Cat", 3), CancellationToken.None);

        result.IsAuthorized.ShouldBeTrue();
        await departmentAuth.Received(1).CanAdministerDepartmentAsync(3, user);
    }
}

public sealed class EntityResolvingAuthorizerTests
{
    private static ClaimsPrincipal Authenticated() => new(new ClaimsIdentity(authenticationType: "test"));

    private static ICurrentUserPrincipal PrincipalOf(ClaimsPrincipal user)
    {
        var p = Substitute.For<ICurrentUserPrincipal>();
        p.Principal.Returns(user);
        return p;
    }

    [Fact]
    public async Task UpdateSection_ResolvesDepartment_FromSection_AndAllows()
    {
        var user = Authenticated();
        var sections = Substitute.For<ISectionsRepository>();
        sections.GetByIdAsync(9).Returns(new Section { Id = 9, DepartmentId = 4, Name = "C" });
        var uow = Substitute.For<IUnitOfWork>();
        uow.SectionsRepository.Returns(sections);
        var departmentAuth = Substitute.For<IDepartmentAuthorizationService>();
        departmentAuth.CanAdministerDepartmentAsync(4, user).Returns(true);
        var sut = new UpdateSectionAuthorizer(PrincipalOf(user), departmentAuth, uow);

        var result = await sut.AuthorizeAsync(new UpdateSectionCommand(9, "New"), CancellationToken.None);

        result.IsAuthorized.ShouldBeTrue();
        await departmentAuth.Received(1).CanAdministerDepartmentAsync(4, user);
    }

    [Fact]
    public async Task UpdateSection_MissingSection_IsDenied()
    {
        var user = Authenticated();
        var sections = Substitute.For<ISectionsRepository>();
        sections.GetByIdAsync(9).Returns<Section>(_ => throw new InvalidOperationException("not found"));
        var uow = Substitute.For<IUnitOfWork>();
        uow.SectionsRepository.Returns(sections);
        var departmentAuth = Substitute.For<IDepartmentAuthorizationService>();
        var sut = new UpdateSectionAuthorizer(PrincipalOf(user), departmentAuth, uow);

        var result = await sut.AuthorizeAsync(new UpdateSectionCommand(9, "New"), CancellationToken.None);

        result.IsAuthorized.ShouldBeFalse();
        await departmentAuth.DidNotReceive().CanAdministerDepartmentAsync(Arg.Any<int>(), Arg.Any<ClaimsPrincipal>());
    }

    [Fact]
    public async Task UpdateCategory_ResolvesDepartment_FromCategory_NotRequestBody()
    {
        var user = Authenticated();
        var categories = Substitute.For<ICategoriesRepository>();
        categories.GetByIdAsync(9).Returns(new Category { Id = 9, DepartmentId = 4, Name = "C" });
        var uow = Substitute.For<IUnitOfWork>();
        uow.CategoriesRepository.Returns(categories);
        var departmentAuth = Substitute.For<IDepartmentAuthorizationService>();
        departmentAuth.CanAdministerDepartmentAsync(4, user).Returns(true);
        var sut = new UpdateCategoryAuthorizer(PrincipalOf(user), departmentAuth, uow);

        var result = await sut.AuthorizeAsync(new UpdateCategoryCommand(9, "New", DepartmentId: 4), CancellationToken.None);

        result.IsAuthorized.ShouldBeTrue();
        await departmentAuth.Received(1).CanAdministerDepartmentAsync(4, user);
    }

    [Fact]
    public async Task UpdateCategory_CannotRenameForeignCategory_ViaSpoofedDepartmentIdInRequest()
    {
        var user = Authenticated();
        var categories = Substitute.For<ICategoriesRepository>();
        categories.GetByIdAsync(9).Returns(new Category { Id = 9, DepartmentId = 4, Name = "C" });
        var uow = Substitute.For<IUnitOfWork>();
        uow.CategoriesRepository.Returns(categories);
        var departmentAuth = Substitute.For<IDepartmentAuthorizationService>();
        departmentAuth.CanAdministerDepartmentAsync(4, user).Returns(false);
        departmentAuth.CanAdministerDepartmentAsync(7, user).Returns(true);
        var sut = new UpdateCategoryAuthorizer(PrincipalOf(user), departmentAuth, uow);

        var result = await sut.AuthorizeAsync(new UpdateCategoryCommand(9, "hijacked", DepartmentId: 7), CancellationToken.None);

        result.IsAuthorized.ShouldBeFalse();
        await departmentAuth.Received(1).CanAdministerDepartmentAsync(4, user);
        await departmentAuth.DidNotReceive().CanAdministerDepartmentAsync(7, user);
    }

    [Fact]
    public async Task UpdateCategory_MissingCategory_IsDenied()
    {
        var user = Authenticated();
        var categories = Substitute.For<ICategoriesRepository>();
        categories.GetByIdAsync(9).Returns<Category>(_ => throw new InvalidOperationException("not found"));
        var uow = Substitute.For<IUnitOfWork>();
        uow.CategoriesRepository.Returns(categories);
        var departmentAuth = Substitute.For<IDepartmentAuthorizationService>();
        var sut = new UpdateCategoryAuthorizer(PrincipalOf(user), departmentAuth, uow);

        var result = await sut.AuthorizeAsync(new UpdateCategoryCommand(9, "New", DepartmentId: 4), CancellationToken.None);

        result.IsAuthorized.ShouldBeFalse();
        await departmentAuth.DidNotReceive().CanAdministerDepartmentAsync(Arg.Any<int>(), Arg.Any<ClaimsPrincipal>());
    }
}

public sealed class CommentAuthorizerTests
{
    private static ClaimsPrincipal Authenticated() => new(new ClaimsIdentity(authenticationType: "test"));

    private static ClaimsPrincipal AuthenticatedWithGuid(Guid g)
    {
        var claims = new[] { new Claim(ClaimTypes.NameIdentifier, g.ToString()) };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    private static ICurrentUserPrincipal PrincipalOf(ClaimsPrincipal user)
    {
        var p = Substitute.For<ICurrentUserPrincipal>();
        p.Principal.Returns(user);
        return p;
    }

    [Fact]
    public async Task AddComment_Denied_WithoutReadAccess()
    {
        var user = Authenticated();
        var authz = Substitute.For<IAssignmentAuthorizationService>();
        authz.CanReadAttachmentsAsync(11, user).Returns(false);
        authz.CanEditAssignmentAsync(11, user).Returns(true);
        var sut = new AddCommentAuthorizer(PrincipalOf(user), authz);

        var result = await sut.AuthorizeAsync(new AddCommentCommand(11, "hi", Guid.NewGuid().ToString()), CancellationToken.None);

        result.IsAuthorized.ShouldBeFalse();
    }

    [Fact]
    public async Task AddComment_Allowed_WithReadAccessOnly()
    {
        var user = Authenticated();
        var authz = Substitute.For<IAssignmentAuthorizationService>();
        authz.CanReadAttachmentsAsync(11, user).Returns(true);
        authz.CanEditAssignmentAsync(11, user).Returns(false);
        var sut = new AddCommentAuthorizer(PrincipalOf(user), authz);

        var result = await sut.AuthorizeAsync(new AddCommentCommand(11, "hi", Guid.NewGuid().ToString()), CancellationToken.None);

        result.IsAuthorized.ShouldBeTrue();
    }

    [Fact]
    public async Task RemoveComment_Author_MayAlwaysDelete_WithoutModeratorCheck()
    {
        var caller = Guid.NewGuid();
        var user = AuthenticatedWithGuid(caller);
        var comments = Substitute.For<ICommentsRepo>();
        comments.GetByIdWithAssignmentAsync(2).Returns(new Comment { Id = 2, AssignmentId = 5, AuthorGuid = caller });
        var uow = Substitute.For<IUnitOfWork>();
        uow.CommentsRepository.Returns(comments);
        var authz = Substitute.For<IAssignmentAuthorizationService>();
        var sut = new RemoveCommentAuthorizer(PrincipalOf(user), authz, uow);

        var result = await sut.AuthorizeAsync(new RemoveCommentCommand(2, caller.ToString()), CancellationToken.None);

        result.IsAuthorized.ShouldBeTrue();
        await authz.DidNotReceive().CanWriteAttachmentsAsync(Arg.Any<int>(), Arg.Any<ClaimsPrincipal>());
    }

    [Fact]
    public async Task RemoveComment_NonAuthor_NeedsWriteAccess()
    {
        var user = AuthenticatedWithGuid(Guid.NewGuid());
        var comments = Substitute.For<ICommentsRepo>();
        comments.GetByIdWithAssignmentAsync(2).Returns(new Comment { Id = 2, AssignmentId = 5, AuthorGuid = Guid.NewGuid() });
        var uow = Substitute.For<IUnitOfWork>();
        uow.CommentsRepository.Returns(comments);
        var authz = Substitute.For<IAssignmentAuthorizationService>();
        authz.CanWriteAttachmentsAsync(5, user).Returns(true);
        var sut = new RemoveCommentAuthorizer(PrincipalOf(user), authz, uow);

        var result = await sut.AuthorizeAsync(new RemoveCommentCommand(2, Guid.NewGuid().ToString()), CancellationToken.None);

        result.IsAuthorized.ShouldBeTrue();
        await authz.Received(1).CanWriteAttachmentsAsync(5, user);
    }
}
