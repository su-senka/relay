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
using Relay.Core.Features.Assignments.Queries.Lookup;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Refs;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// `#` references: the lookup offers the sidebar department's tasks (its own and
/// those shared into it, D21), the number first, never the task being written in; the resolve
/// answers a stub for what the reader may not open and the parent only when they may open it.
/// </summary>
public sealed class RefsLookupResolveTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _avery = Guid.NewGuid();
    private readonly Guid _pat = Guid.NewGuid();
    private int _department7, _department8;
    private int _a, _aChild, _b, _locked, _lockedSub, _foreign, _shared;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();

        var department7 = new Department { Code = 7, DepartmentName = "Sedm", Abbreviation = "S" };
        var department8 = new Department { Code = 8, DepartmentName = "Osm", Abbreviation = "O" };
        ctx.Departments.AddRange(department7, department8);
        ctx.People.AddRange(new Person { GUID = _avery }, new Person { GUID = _pat });
        await ctx.SaveChangesAsync(Ct);

        Assignment Seed(Guid by, string name, string path, string code, Department department, int? parentId = null)
        {
            var a = Assignment.Create(by, name, "", 2026, path.Count(c => c == '/') - 1, parentId, null,
                new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow, responsibleGuid: by);
            a.AssignHierarchyPath(HierarchyId.Parse(path));
            a.AssignCode(code);
            a.SetPrimaryDepartment(department.Id);
            ctx.Assignments.Add(a);
            return a;
        }

        var a = Seed(_avery, "Budget plan", "/1/", "7 26 001", department7);
        var b = Seed(_pat, "Budget", "/2/", "7 26 002", department7);
        var locked = Seed(_pat, "Secret plan", "/3/", "7 26 004", department7);
        locked.Lock(_pat, DateTime.UtcNow);
        var foreign = Seed(_pat, "Other plan", "/4/", "8 26 001", department8);
        var shared = Seed(_pat, "Shared plan", "/5/", "8 26 002", department8);
        await ctx.SaveChangesAsync(Ct);
        shared.AddDepartment(department7.Id);
        var child = Seed(_avery, "Forecast plan", "/1/1/", "7 26 001 001", department7, a.Id);
        var lockedSub = Seed(_pat, "Partial plan", "/3/1/", "7 26 004 001", department7, locked.Id);
        lockedSub.AddParticipant(_avery, Relationship.Coworker);
        await ctx.SaveChangesAsync(Ct);

        (_department7, _department8) = (department7.Id, department8.Id);
        (_a, _aChild, _b, _locked, _lockedSub, _foreign, _shared) = (a.Id, child.Id, b.Id, locked.Id, lockedSub.Id, foreign.Id, shared.Id);
    }

    /// <summary>The handlers as the API runs them for Avery, a member of department 7.</summary>
    private (LookupAssignmentsHandler Lookup, ResolveRefsHandler Resolve, IAsyncDisposable Context) AsAvery()
    {
        var ctx = CreateContext();
        var current = Substitute.For<ICurrentUserPrincipal>();
        current.Principal.Returns(new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, _avery.ToString()), new Claim(Relay.Core.Extensions.RelayClaimTypes.Department, "7")], "test")));

        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.Returns(new AssignmentRepository(ctx));
        uow.DepartmentRepository.Returns(new DepartmentsRepository(ctx));
        var visibility = new AssignmentVisibilityResolver(current, uow);

        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPeopleAsync(Arg.Any<IReadOnlyCollection<Guid>>()).Returns(ci => ci.Arg<IReadOnlyCollection<Guid>>()
            .Select(g => new DirectoryPerson { Guid = g.ToString(), DisplayName = g == _pat ? "Jamie Fox" : "Avery Cole", Email = "x@example.com" })
            .ToList());

        return (new LookupAssignmentsHandler(uow, visibility, new RefScope(current, uow)),
            new ResolveRefsHandler(uow, visibility, directory, new PersonsMapper()), ctx);
    }

    [Fact]
    public async Task The_number_typed_without_the_department_comes_first_and_another_department_is_left_out()
    {
        var (lookup, _, ctx) = AsAvery();
        await using var _ = ctx;

        var found = await lookup.Handle(new LookupAssignmentsQuery("26 001", _department7), Ct);

        found[0].Id.ShouldBe(_a);
        found.Select(f => f.Id).ShouldNotContain(_foreign);
    }

    [Fact]
    public async Task By_title_it_offers_the_department_and_shared_in_tasks_never_a_locked_one()
    {
        var (lookup, _, ctx) = AsAvery();
        await using var _ = ctx;

        var ids = (await lookup.Handle(new LookupAssignmentsQuery("Plan", _department7), Ct)).Select(f => f.Id).ToList();

        ids.ShouldContain(_a);
        ids.ShouldContain(_aChild);
        ids.ShouldContain(_shared);
        ids.ShouldNotContain(_locked);
        ids.ShouldNotContain(_foreign);
    }

    [Fact]
    public async Task The_task_being_written_in_is_left_out()
    {
        var (lookup, _, ctx) = AsAvery();
        await using var _ = ctx;

        var ids = (await lookup.Handle(new LookupAssignmentsQuery("Plan", _department7, ExcludeId: _a), Ct)).Select(f => f.Id).ToList();

        ids.ShouldNotContain(_a);
        ids.ShouldContain(_aChild);
    }

    [Fact]
    public async Task A_department_the_caller_may_not_act_for_is_refused()
    {
        var (lookup, _, ctx) = AsAvery();
        await using var _ = ctx;

        await Should.ThrowAsync<UnauthorizedAccessException>(() => lookup.Handle(new LookupAssignmentsQuery("Plan", _department8), Ct));
    }

    [Fact]
    public async Task An_empty_term_finds_nothing()
    {
        var (lookup, _, ctx) = AsAvery();
        await using var _ = ctx;

        (await lookup.Handle(new LookupAssignmentsQuery("  ", _department7), Ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Resolve_answers_each_id_once_and_a_stub_for_what_the_reader_may_not_open()
    {
        var (_, resolve, ctx) = AsAvery();
        await using var _ = ctx;

        var refs = (await resolve.Handle(new ResolveRefsQuery([_b, _locked, 999_999, _b]), Ct)).Assignments;

        refs.Select(r => r.Id).ShouldBe([_b, _locked, 999_999]);
        var b = refs[0];
        b.Visible.ShouldBeTrue();
        b.Code.ShouldBe("7 26 002");
        b.Name.ShouldBe("Budget");
        refs[1].ShouldSatisfyAllConditions(r => r.Visible.ShouldBeFalse(), r => r.Code.ShouldBeNull(), r => r.Name.ShouldBeNull());
        refs[2].Visible.ShouldBeFalse();
    }

    [Fact]
    public async Task Resolve_names_the_parent_only_when_the_reader_may_open_it()
    {
        var (_, resolve, ctx) = AsAvery();
        await using var _ = ctx;

        var refs = (await resolve.Handle(new ResolveRefsQuery([_aChild, _lockedSub]), Ct)).Assignments;

        refs[0].Parent.ShouldNotBeNull().Code.ShouldBe("7 26 001");
        refs[1].Visible.ShouldBeTrue();
        refs[1].Parent.ShouldBeNull();
    }
}
