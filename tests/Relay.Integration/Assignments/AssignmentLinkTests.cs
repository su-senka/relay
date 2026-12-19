using System.Security.Claims;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Common;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Commands.Links;
using Relay.Core.Features.Assignments.Queries.Links;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Auditing.Queries.GetAssignmentHistory;
using Relay.Core.Features.Persons.Mapping;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// "Related to": one link shows on both tasks and in both histories; a
/// task the reader may not open is a stub, there and in the history; any level, department and year.
/// </summary>
public sealed class AssignmentLinkTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _admin = Guid.NewGuid();
    private readonly Guid _avery = Guid.NewGuid();
    private readonly Guid _pat = Guid.NewGuid();
    private int _a, _aChild, _b, _old, _locked;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();

        var department = new Department { Code = 7, DepartmentName = "Sedm", Abbreviation = "S" };
        ctx.Departments.Add(department);
        ctx.People.AddRange(new Person { GUID = _admin }, new Person { GUID = _avery }, new Person { GUID = _pat });
        await ctx.SaveChangesAsync(Ct);

        Assignment Seed(Guid by, string name, string path, string code, int year = 2026, int? parentId = null)
        {
            var a = Assignment.Create(by, name, "", year, path.Count(c => c == '/') - 1, parentId, null,
                new DateTime(year, 1, 1), new DateTime(year, 12, 31), 0, DateTime.UtcNow, responsibleGuid: by);
            a.AssignHierarchyPath(HierarchyId.Parse(path));
            a.AssignCode(code);
            a.SetPrimaryDepartment(department.Id);
            a.AddDepartment(department.Id);
            ctx.Assignments.Add(a);
            return a;
        }

        var a = Seed(_avery, "Budget plan", "/1/", "7 26 001");
        var b = Seed(_pat, "Budget", "/2/", "7 26 002");
        var old = Seed(_pat, "Last year's plan", "/3/", "7 25 004", year: 2025);
        var locked = Seed(_pat, "Secret plan", "/4/", "7 26 004");
        locked.Lock(_pat, DateTime.UtcNow);
        await ctx.SaveChangesAsync(Ct);
        var child = Seed(_avery, "Forecast plan", "/1/1/", "7 26 001 001", parentId: a.Id);
        await ctx.SaveChangesAsync(Ct);

        (_a, _aChild, _b, _old, _locked) = (a.Id, child.Id, b.Id, old.Id, locked.Id);
    }

    /// <summary>One request as the API runs it, for <paramref name="viewer"/>: a member of the department, or a super-admin.</summary>
    private sealed class Scope : IAsyncDisposable
    {
        public required RelayContext Context { get; init; }
        public required AssignmentLinkHandler Links { get; init; }
        public required AssignmentLinkQueryHandler Queries { get; init; }
        public required GetAssignmentHistoryHandler History { get; init; }
        public required AssignmentRepository Repository { get; init; }
        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    private Scope For(Guid viewer, bool superAdmin = false)
    {
        var audit = new AuditContext();
        var accessor = Substitute.For<ICurrentUserAccessor>();
        accessor.UserId.Returns(viewer);
        var options = new DbContextOptionsBuilder<RelayContext>()
            .UseSqlServer(Fixture.ConnectionString, o => o.UseHierarchyId())
            .AddInterceptors(new AuditSaveChangesInterceptor(accessor, audit))
            .Options;
        var ctx = new RelayContext(options);

        Claim[] claims = [new(ClaimTypes.NameIdentifier, viewer.ToString()), new(Relay.Core.Extensions.RelayClaimTypes.Department, "7"),
            .. superAdmin ? [new Claim(ClaimTypes.Role, "SuperAdministrator")] : Array.Empty<Claim>()];
        var principal = Substitute.For<ICurrentUserPrincipal>();
        principal.Principal.Returns(new ClaimsPrincipal(new ClaimsIdentity(claims, "test")));

        var repository = new AssignmentRepository(ctx);
        var uow = new UnitOfWork(ctx, repository,
            Substitute.For<IAttachmentsRepository>(), Substitute.For<ICategoriesRepository>(), Substitute.For<ISectionsRepository>(),
            Substitute.For<ICommentsRepo>(), Substitute.For<IPositionsRepository>(),
            new PeopleRepository(ctx, NullLogger<PeopleRepository>.Instance), Substitute.For<IReservationsRepository>(),
            Substitute.For<ITagRepository>(), new DepartmentsRepository(ctx), Substitute.For<INotificationSettingsRepository>(),
            Substitute.For<INotificationRepository>(), Substitute.For<IProfilePhotoRepository>());
        var visibility = new AssignmentVisibilityResolver(principal, uow);

        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Arg.Any<Guid>()).Returns(new DirectoryPerson { Email = "Not Found" });

        return new Scope
        {
            Context = ctx,
            Repository = repository,
            Links = new AssignmentLinkHandler(uow, visibility, accessor, audit),
            Queries = new AssignmentLinkQueryHandler(uow, visibility),
            History = new GetAssignmentHistoryHandler(visibility, uow, new AssignmentHistoryService(ctx), directory,
                Substitute.For<IPersonsMapper>(), new MemoryCache(new MemoryCacheOptions())),
        };
    }

    private async Task<int> LinkAsync(int one, int other, Guid? by = null)
    {
        await using var scope = For(by ?? _admin, superAdmin: by is null);
        return await scope.Links.Handle(new AddAssignmentLinkCommand(one, other), Ct);
    }

    private async Task<List<AssignmentChangeLogEntry>> LogAsync(AssignmentChangeKind kind)
    {
        await using var ctx = CreateContext();
        return await ctx.ChangeLog.Where(e => e.Kind == kind).ToListAsync(Ct);
    }

    [Fact]
    public async Task A_link_made_from_one_task_shows_on_both_and_in_both_histories()
    {
        await LinkAsync(_a, _b, _avery);

        await using var scope = For(_avery);
        (await scope.Queries.Handle(new GetAssignmentLinksQuery(_a), Ct)).ShouldHaveSingleItem().Target!.Id.ShouldBe(_b);
        var fromB = (await scope.Queries.Handle(new GetAssignmentLinksQuery(_b), Ct)).ShouldHaveSingleItem().Target!;
        (fromB.Id, fromB.Code, fromB.Name, fromB.DepartmentAbbreviation).ShouldBe((_a, "7 26 001", "Budget plan", "S"));

        var added = await LogAsync(AssignmentChangeKind.LinkAdded);
        added.Select(e => e.AssignmentId).ShouldBe([_a, _b], ignoreOrder: true);
        var onA = added.Single(e => e.AssignmentId == _a).Fields.ShouldHaveSingleItem();
        (onA.Field, onA.To, onA.ToLabel).ShouldBe((AuditFieldKeys.Link, _b.ToString(), "7 26 002 Budget"));
        added.ShouldAllBe(e => e.ActorGuid == _avery && !e.IsSystemGenerated);
    }

    [Fact]
    public async Task A_reader_who_may_not_open_the_other_task_sees_a_stub_in_the_links_and_in_the_history()
    {
        await LinkAsync(_a, _locked);

        await using var scope = For(_avery);
        (await scope.Queries.Handle(new GetAssignmentLinksQuery(_a), Ct)).ShouldHaveSingleItem().Target.ShouldBeNull();

        var history = await scope.History.Handle(new GetAssignmentHistoryQuery(_a, 3650, 50), Ct);
        var line = history.Entries.SelectMany(e => e.Items).Single(i => i.Kind == nameof(AssignmentChangeKind.LinkAdded))
            .Fields.ShouldHaveSingleItem();
        (line.To, line.ToLabel).ShouldBe((null, GetAssignmentHistoryHandler.HiddenLink));
    }

    [Fact]
    public async Task A_task_the_caller_may_not_open_cannot_be_linked()
        => await Should.ThrowAsync<KeyNotFoundException>(() => LinkAsync(_a, _locked, _avery));

    [Fact]
    public async Task The_same_two_tasks_are_linked_once_whichever_side_asks()
    {
        await LinkAsync(_a, _b);

        var refused = await Should.ThrowAsync<ValidationException>(() => LinkAsync(_b, _a));
        refused.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(AssignmentLinkHandler.AlreadyLinked);
    }

    [Fact]
    public async Task Removing_it_from_the_other_side_removes_it_for_both_and_says_so_in_both_histories()
    {
        var link = await LinkAsync(_a, _b);

        await using (var scope = For(_admin, superAdmin: true))
            await scope.Links.Handle(new RemoveAssignmentLinkCommand(_b, link), Ct);

        await using var read = For(_avery);
        (await read.Queries.Handle(new GetAssignmentLinksQuery(_a), Ct)).ShouldBeEmpty();
        (await LogAsync(AssignmentChangeKind.LinkRemoved)).Select(e => e.AssignmentId).ShouldBe([_a, _b], ignoreOrder: true);
    }

    [Fact]
    public async Task A_link_is_removed_only_through_one_of_its_own_tasks()
    {
        var link = await LinkAsync(_a, _b);

        await using var scope = For(_admin, superAdmin: true);
        await Should.ThrowAsync<KeyNotFoundException>(() => scope.Links.Handle(new RemoveAssignmentLinkCommand(_old, link), Ct));
    }

    [Fact]
    public async Task A_deleted_task_hides_its_links_and_keeps_their_rows()
    {
        await LinkAsync(_a, _b);
        await LinkAsync(_a, _old);

        // Delete is a soft delete: the links stay, for a restore, but no read shows them.
        await using (var scope = For(_admin, superAdmin: true))
        {
            (await scope.Context.Assignments.SingleAsync(x => x.Id == _b, Ct)).SoftDelete(DateTime.UtcNow);
            (await scope.Context.Assignments.SingleAsync(x => x.Id == _old, Ct)).SoftDelete(DateTime.UtcNow);
            await scope.Context.SaveChangesAsync(Ct);
        }

        await using var read = For(_avery);
        (await read.Queries.Handle(new GetAssignmentLinksQuery(_a), Ct)).ShouldBeEmpty();
        (await read.Repository.CountLinksAsync([_a], Ct)).ShouldBeEmpty();
        (await read.Context.AssignmentLinks.IgnoreQueryFilters().CountAsync(Ct)).ShouldBe(2, "a soft-deleted end keeps its rows");
    }

    [Fact]
    public async Task The_picker_finds_any_level_and_year_but_not_the_task_itself_a_linked_one_or_a_hidden_one()
    {
        await LinkAsync(_a, _b);

        await using var scope = For(_avery);
        // Case ignored, as in the list search.
        var found = await scope.Queries.Handle(new SearchLinkCandidatesQuery(_a, "PLAN"), Ct);
        found.Select(f => f.Id).ShouldBe([_aChild, _old], "newest year first, then by number");

        (await scope.Queries.Handle(new SearchLinkCandidatesQuery(_a, "726002"), Ct)).ShouldBeEmpty("already linked");
        (await scope.Queries.Handle(new SearchLinkCandidatesQuery(_b, "budget"), Ct)).ShouldBeEmpty("already linked, seen from the other side");
        (await scope.Queries.Handle(new SearchLinkCandidatesQuery(_b, "7 25 004"), Ct)).ShouldHaveSingleItem().Year.ShouldBe(2025);
    }

    [Fact]
    public async Task A_task_of_2027_finds_and_links_a_task_of_2023_by_its_number()
    {
        // A multi-year building project links back to its older tasks.
        int y2027, y2023;
        await using (var ctx = CreateContext())
        {
            var departmentId = await ctx.Departments.Where(u => u.Code == 7).Select(u => u.Id).SingleAsync(Ct);
            Assignment Seed(string name, string path, string code, int year)
            {
                var a = Assignment.Create(_avery, name, "", year, 1, null, null,
                    new DateTime(year, 1, 1), new DateTime(year, 12, 31), 0, DateTime.UtcNow, responsibleGuid: _avery);
                a.AssignHierarchyPath(HierarchyId.Parse(path));
                a.AssignCode(code);
                a.SetPrimaryDepartment(departmentId);
                a.AddDepartment(departmentId);
                ctx.Assignments.Add(a);
                return a;
            }
            var newer = Seed("Stavba haly, 2. etapa", "/5/", "7 27 001", 2027);
            var older = Seed("Stavba haly, projekt", "/6/", "7 23 012", 2023);
            await ctx.SaveChangesAsync(Ct);
            (y2027, y2023) = (newer.Id, older.Id);
        }

        await using (var scope = For(_avery))
        {
            var found = (await scope.Queries.Handle(new SearchLinkCandidatesQuery(y2027, "7 23 012"), Ct)).ShouldHaveSingleItem();
            (found.Id, found.Year).ShouldBe((y2023, 2023));
        }

        await LinkAsync(y2027, y2023, _avery);

        await using var after = For(_avery);
        (await after.Queries.Handle(new GetAssignmentLinksQuery(y2027), Ct)).ShouldHaveSingleItem().Target!.Id.ShouldBe(y2023);
        (await after.Queries.Handle(new GetAssignmentLinksQuery(y2023), Ct)).ShouldHaveSingleItem().Target!.Id.ShouldBe(y2027);
    }

    [Fact]
    public async Task List_rows_count_the_links_of_each_task()
    {
        await LinkAsync(_a, _b);
        await LinkAsync(_a, _old);

        await using var scope = For(_avery);
        var counts = await scope.Repository.CountLinksAsync([_a, _b, _aChild], Ct);
        counts.ShouldBe(new Dictionary<int, int> { [_a] = 2, [_b] = 1 });
    }
}
