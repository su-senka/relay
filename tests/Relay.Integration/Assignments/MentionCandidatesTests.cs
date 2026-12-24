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
using Relay.Core.Features.Assignments.Queries.MentionCandidates;
using Relay.Core.Features.Persons.Mapping;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// The `@` menu: the task's people first, by role (Solver, Responsible,
/// Coworker, Informed), then the directory; never the caller; 404 for a task the caller can't open.
/// </summary>
public sealed class MentionCandidatesTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _avery = Guid.NewGuid();   // the caller, Responsible
    private readonly Guid _sol = Guid.NewGuid();
    private readonly Guid _cyril = Guid.NewGuid();
    private readonly Guid _ivo = Guid.NewGuid();
    private readonly Guid _pat = Guid.NewGuid();
    private readonly Guid _dir = Guid.NewGuid();
    private int _id, _locked;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();

        var department = new Department { Code = 7, DepartmentName = "U", Abbreviation = "U" };
        ctx.Departments.Add(department);
        ctx.People.AddRange(new[] { _avery, _sol, _cyril, _ivo, _pat }.Select(g => new Person { GUID = g }));
        await ctx.SaveChangesAsync(Ct);

        Assignment Seed(Guid owner, string path, string code)
        {
            var a = Assignment.Create(owner, "Task", "", 2026, 0, null, null,
                new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow, responsibleGuid: owner);
            a.AssignHierarchyPath(HierarchyId.Parse(path));
            a.AssignCode(code);
            a.SetPrimaryDepartment(department.Id);
            ctx.Assignments.Add(a);
            return a;
        }

        var task = Seed(_avery, "/1/", "7 26 001");
        task.AddParticipant(_ivo, Relationship.Informed);
        task.AddParticipant(_cyril, Relationship.Coworker);
        task.AddParticipant(_sol, Relationship.Solver);
        var locked = Seed(_pat, "/2/", "7 26 002");
        locked.Lock(_pat, DateTime.UtcNow);
        await ctx.SaveChangesAsync(Ct);
        (_id, _locked) = (task.Id, locked.Id);
    }

    private async Task<List<MentionCandidateResponse>> AsAvery(int id, string term)
    {
        await using var ctx = CreateContext();
        var current = Substitute.For<ICurrentUserPrincipal>();
        current.Principal.Returns(new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, _avery.ToString()), new Claim(Relay.Core.Extensions.RelayClaimTypes.Department, "7")], "test")));

        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.Returns(new AssignmentRepository(ctx));
        uow.DepartmentRepository.Returns(new DepartmentsRepository(ctx));

        var names = new Dictionary<Guid, string>
        {
            [_avery] = "Rowan Owens", [_sol] = "Kim Sawyer", [_cyril] = "Cyril Coworker", [_ivo] = "Adam Informed", [_dir] = "Devon Price",
        };
        DirectoryPerson User(Guid g) => new() { Guid = g.ToString(), DisplayName = names[g], Email = $"{g}@example.com" };
        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPeopleAsync(Arg.Any<IReadOnlyCollection<Guid>>())
            .Returns(ci => ci.Arg<IReadOnlyCollection<Guid>>().Where(names.ContainsKey).Select(User).ToList());
        directory.SearchAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>())
            .Returns(new[] { User(_avery), User(_dir), User(_ivo) }.AsEnumerable());

        var handler = new MentionCandidatesHandler(uow, new AssignmentVisibilityResolver(current, uow), directory, new PersonsMapper(), current);
        return await handler.Handle(new MentionCandidatesQuery(id, term), Ct);
    }

    [Fact]
    public async Task The_tasks_people_come_by_role_never_the_caller()
    {
        var rows = await AsAvery(_id, "");

        rows.Select(r => r.Guid).ShouldBe([_sol.ToString(), _cyril.ToString(), _ivo.ToString()]);
        rows.ShouldAllBe(r => r.IsParticipant);
    }

    [Fact]
    public async Task Then_the_directory_without_duplicates_or_the_caller()
    {
        // Every name has an "r", so all three of the task's people match and the directory follows.
        var rows = await AsAvery(_id, "r");

        rows.Select(r => r.Guid).ShouldBe([_sol.ToString(), _cyril.ToString(), _ivo.ToString(), _dir.ToString()]);
        rows.Last().IsParticipant.ShouldBeFalse();
    }

    [Fact]
    public async Task A_task_the_caller_cannot_open_is_not_found()
        => await Should.ThrowAsync<KeyNotFoundException>(() => AsAvery(_locked, ""));
}
