using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Models;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// SEC-18: the file-name part of the list search matches only tasks whose
/// attachments the reader may open. Names, codes and descriptions are searched as before.
/// </summary>
public sealed class AttachmentNameSearchTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private const int DepartmentCode = 10;

    private readonly Guid _creator = Guid.NewGuid();
    private readonly Guid _solver = Guid.NewGuid();
    private readonly Guid _uninvolved = Guid.NewGuid();
    private readonly Guid _adminOfA = Guid.NewGuid();
    private readonly Guid _superAdmin = Guid.NewGuid();
    private int _departmentA, _task;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var department = new Department { Code = DepartmentCode, DepartmentName = "A", Abbreviation = "A" };
        ctx.Departments.Add(department);
        ctx.People.AddRange(new Person { GUID = _creator }, new Person { GUID = _solver }, new Person { GUID = _uninvolved },
            new Person { GUID = _adminOfA }, new Person { GUID = _superAdmin });
        await ctx.SaveChangesAsync(ct);
        department.Admins.Add(await ctx.People.SingleAsync(p => p.GUID == _adminOfA, ct));
        _departmentA = department.Id;

        var task = Assignment.Create(_creator, "Budget", "", 2026, 1, null, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        task.AssignHierarchyPath(HierarchyId.Parse("/1/"));
        task.AssignCode("10 26 001");
        task.SetPrimaryDepartment(_departmentA);
        task.AddParticipant(_solver, Relationship.Solver);
        ctx.Assignments.Add(task);
        await ctx.SaveChangesAsync(ct);
        _task = task.Id;

        ctx.Attachments.Add(new Attachment
        {
            AssignmentId = _task, AuthorGuid = _creator, Name = "secret-plan.docx", ContentType = "application/octet-stream",
            FilePath = "a.docx", DateInserted = DateTime.UtcNow,
        });
        await ctx.SaveChangesAsync(ct);
    }

    [Fact]
    public async Task An_uninvolved_member_does_not_find_the_task_by_a_file_name()
    {
        var node = await SearchAs(_uninvolved, "secret");

        node.ShouldBeNull();
    }

    [Theory]
    [InlineData("solver")]
    [InlineData("admin")]
    [InlineData("super")]
    public async Task Those_who_may_open_the_attachments_find_the_task_by_a_file_name(string who)
    {
        var node = await SearchAs(who switch { "solver" => _solver, "admin" => _adminOfA, _ => _superAdmin }, "secret", superAdmin: who == "super");

        node.ShouldNotBeNull();
        node.MatchedInAttachment.ShouldBeTrue();
    }

    [Fact]
    public async Task An_uninvolved_member_still_finds_the_task_by_its_name()
    {
        var node = await SearchAs(_uninvolved, "budget");

        node.ShouldNotBeNull();
        node.MatchedInAttachment.ShouldBeFalse();
    }

    private async Task<AssignmentTreeNode?> SearchAs(Guid user, string search, bool superAdmin = false)
    {
        await using var ctx = CreateContext();
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, user.ToString()), new(Relay.Core.Extensions.RelayClaimTypes.Department, DepartmentCode.ToString())];
        if (superAdmin)
            claims.Add(new Claim(ClaimTypes.Role, "SuperAdministrator"));
        var current = Substitute.For<ICurrentUserPrincipal>();
        current.Principal.Returns(new ClaimsPrincipal(new ClaimsIdentity(claims, "test")));

        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.Returns(new AssignmentRepository(ctx));
        uow.DepartmentRepository.Returns(new DepartmentsRepository(ctx));

        var ct = TestContext.Current.CancellationToken;
        var visibility = await new AssignmentVisibilityResolver(current, uow).ForDepartmentAsync(_departmentA, ct);
        var page = await new AssignmentRepository(ctx).GetGridTreeAsync(
            new AssignmentGridFilters { Year = 2026, DepartmentId = _departmentA, Skip = 0, Take = 50, Search = search }, visibility, ct);
        return page.Nodes.SingleOrDefault(n => n.Id == _task);
    }
}
