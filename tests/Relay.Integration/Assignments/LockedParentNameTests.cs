using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using Relay.Core.Common;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Contracts.Queries.ListPersonalAssignments;
using Relay.Core.Features.Assignments.Queries.ListPersonalAssignments;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// SEC-17: the flat lists name a task's parent only to a reader who may open that parent. A Coworker
/// on a sub-task of a locked root must not learn the root's code or name.
/// </summary>
public sealed class LockedParentNameTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _lockOwner = Guid.NewGuid();
    private readonly Guid _participant = Guid.NewGuid();
    private int _root, _sub;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var department = new Department { Code = 10, DepartmentName = "A", Abbreviation = "A" };
        ctx.Departments.Add(department);
        ctx.People.AddRange(new Person { GUID = _lockOwner }, new Person { GUID = _participant });
        await ctx.SaveChangesAsync(ct);

        var root = Node("10 26 001", "Secret root", "/1/", 1, null, department.Id);
        root.Lock(_lockOwner, DateTime.UtcNow);
        ctx.Assignments.Add(root);
        await ctx.SaveChangesAsync(ct);

        var sub = Node("10 26 001 001", "Sub-task", "/1/1/", 2, root.Id, department.Id);
        sub.AddParticipant(_participant, Relationship.Coworker);
        sub.AddParticipant(_lockOwner, Relationship.Solver);
        ctx.Assignments.Add(sub);
        await ctx.SaveChangesAsync(ct);
        (_root, _sub) = (root.Id, sub.Id);
    }

    [Fact]
    public async Task A_participant_on_the_sub_task_gets_no_parent_code_or_name()
    {
        var row = (await PersonalListAs(_participant)).Single(r => r.Id == _sub);

        row.ParentCode.ShouldBeNull();
        row.ParentName.ShouldBeNull();
    }

    [Fact]
    public async Task The_lock_owner_still_gets_the_parent()
    {
        var row = (await PersonalListAs(_lockOwner)).Single(r => r.Id == _sub);

        row.ParentCode.ShouldBe("10 26 001");
        row.ParentName.ShouldBe("Secret root");
    }

    private async Task<List<ListPersonalAssignmentsAssignmentsResponse>> PersonalListAs(Guid user)
    {
        await using var ctx = CreateContext();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, user.ToString()), new Claim(Relay.Core.Extensions.RelayClaimTypes.Department, "10")], "test"));
        var current = Substitute.For<ICurrentUserPrincipal>();
        current.Principal.Returns(principal);

        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.Returns(new AssignmentRepository(ctx));
        uow.DepartmentRepository.Returns(new DepartmentsRepository(ctx));

        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Arg.Any<Guid>()).Returns(ci => new DirectoryPerson { Guid = ci.Arg<Guid>().ToString(), DisplayName = "Someone" });

        var handler = new ListPersonalAssignmentsHandler(uow, directory, new AssignmentVisibilityResolver(current, uow));
        var response = await handler.Handle(
            new ListPersonalAssignmentsQuery(new ListPersonalAssingmentsRequest
            {
                PersonGuid = user, YearFilter = 2026, IncludeSubAssignments = true, Skip = 0, Take = 50,
            }),
            TestContext.Current.CancellationToken);
        return response.Items.ToList();
    }

    private Assignment Node(string code, string name, string path, int level, int? parentId, int departmentId)
    {
        var a = Assignment.Create(_lockOwner, name, "", 2026, level, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(departmentId);
        return a;
    }
}
