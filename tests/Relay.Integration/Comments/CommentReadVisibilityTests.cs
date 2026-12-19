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
using Relay.Core.Features.Comments.Queries.GetComments;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Comments;

/// <summary>Comments are read under the rule of the task detail (SEC-02): a hidden task gives 404.</summary>
public sealed class CommentReadVisibilityTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _lockOwner = Guid.NewGuid();
    private readonly Guid _participant = Guid.NewGuid();
    private readonly Guid _outsider = Guid.NewGuid();
    private int _department, _locked, _open;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();
        var department = new Department { Code = 1000, DepartmentName = "A", Abbreviation = "A" };
        ctx.Departments.Add(department);
        ctx.People.AddRange(new Person { GUID = _lockOwner }, new Person { GUID = _participant }, new Person { GUID = _outsider });
        await ctx.SaveChangesAsync(ct);
        _department = department.Id;

        var locked = Node("1000 26 001", "/1/");
        locked.AddParticipant(_participant, Relationship.Solver);
        locked.Lock(_lockOwner, DateTime.UtcNow);
        var open = Node("1000 26 002", "/2/");
        ctx.Assignments.AddRange(locked, open);
        await ctx.SaveChangesAsync(ct);
        (_locked, _open) = (locked.Id, open.Id);

        ctx.Comments.AddRange(
            new Comment { AssignmentId = _locked, AuthorGuid = _lockOwner, DateCreated = DateTime.UtcNow, Text = "secret" },
            new Comment { AssignmentId = _open, AuthorGuid = _lockOwner, DateCreated = DateTime.UtcNow, Text = "public" });
        await ctx.SaveChangesAsync(ct);
    }

    private Assignment Node(string code, string path)
    {
        var a = Assignment.Create(_lockOwner, code, "", 2026, 1, null, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(_department);
        a.AddDepartment(_department);
        return a;
    }

    private async Task<IReadOnlyList<string>> ReadAs(Guid user, int assignmentId)
    {
        await using var ctx = CreateContext();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, user.ToString()), new Claim(Relay.Core.Extensions.RelayClaimTypes.Department, "1000")], "test"));
        var current = Substitute.For<ICurrentUserPrincipal>();
        current.Principal.Returns(principal);

        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.Returns(new AssignmentRepository(ctx));
        uow.DepartmentRepository.Returns(new DepartmentsRepository(ctx));
        uow.CommentsRepository.Returns(new CommentsRepository(ctx));

        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Arg.Any<Guid>()).Returns(new DirectoryPerson { DisplayName = "X", Guid = _lockOwner.ToString() });

        var handler = new GetCommentsHandler(uow, directory, new AssignmentVisibilityResolver(current, uow));
        var result = await handler.Handle(new GetCommentsQuery(assignmentId), TestContext.Current.CancellationToken);
        return result.Select(c => c.Text).ToList();
    }

    [Fact]
    public async Task An_outsider_gets_404_for_the_comments_of_a_locked_task()
        => await Should.ThrowAsync<KeyNotFoundException>(() => ReadAs(_outsider, _locked));

    [Fact]
    public async Task An_outsider_reads_the_comments_of_an_open_task()
        => (await ReadAs(_outsider, _open)).ShouldBe(["public"]);

    [Fact]
    public async Task A_participant_reads_the_comments_of_the_locked_task()
        => (await ReadAs(_participant, _locked)).ShouldBe(["secret"]);
}
