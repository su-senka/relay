using System.Security.Claims;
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
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.MyWork;
using Relay.Core.Features.Persons.Mapping;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// My work: each block shows what it says, in the chosen year, and a
/// task the person may not open (locked away) is in none of them.
/// </summary>
public sealed class MyWorkTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private const int Year = 2026;

    private readonly Guid _me = Guid.NewGuid();
    private readonly Guid _avery = Guid.NewGuid();
    /// <summary>Has me as deputy.</summary>
    private readonly Guid _pat = Guid.NewGuid();
    /// <summary>Holds the position holder function; has me as deputy.</summary>
    private readonly Guid _boss = Guid.NewGuid();

    private int _department;
    private int _late, _coworking, _informed, _lastYear, _done, _lockedMine, _hidden;
    private int _byMe, _byFunction, _byOwner, _imSolver, _notMine, _lockedFunction;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();

        var department = new Department { Code = 7, DepartmentName = "Sedm", Abbreviation = "S" };
        ctx.Departments.Add(department);
        ctx.People.AddRange(
            new Person { GUID = _me }, new Person { GUID = _avery },
            new Person { GUID = _pat, DeputyGuid = _me }, new Person { GUID = _boss, DeputyGuid = _me });
        await ctx.SaveChangesAsync(Ct);
        var function = new Position { DepartmentId = department.Id, ManagerGuid = _boss, Abbreviation = "CFO", PositionName = "Chief Financial Officer" };
        ctx.Positions.Add(function);
        await ctx.SaveChangesAsync(Ct);
        _department = department.Id;

        var next = 0;
        Assignment Seed(Guid by, string name, DateTime due, int year = Year, Assignment? parent = null, Guid? owner = null)
        {
            next++;
            var path = parent is null ? $"/{next}/" : $"{parent.HierarchyPath}{next}/";
            var a = Assignment.Create(by, name, "", year, path.Count(c => c == '/') - 2, parent?.Id, null,
                new DateTime(year, 1, 1), due, 0, DateTime.UtcNow, responsibleGuid: owner ?? by);
            a.AssignHierarchyPath(HierarchyId.Parse(path));
            a.AssignCode($"7 {year % 100} {next:000}");
            a.SetPrimaryDepartment(department.Id);
            a.AddDepartment(department.Id);
            ctx.Assignments.Add(a);
            return a;
        }

        // My work in progress.
        var late = Seed(_avery, "Overdue", new DateTime(Year, 3, 1));
        late.AddParticipant(_me, Relationship.Solver);
        var coworking = Seed(_avery, "Coworker", new DateTime(Year, 12, 31));
        coworking.AddParticipant(_me, Relationship.Coworker);
        var informed = Seed(_avery, "Informed", new DateTime(Year, 12, 31));
        informed.AddParticipant(_me, Relationship.Informed);
        var lastYear = Seed(_avery, "Last year's", new DateTime(Year - 1, 12, 31), year: Year - 1);
        lastYear.AddParticipant(_me, Relationship.Solver);
        // Moved on to this year, so it stays in its own: an open task that was not moved runs into this year too.
        lastYear.MarkTransferred();
        var done = Seed(_avery, "Completed", new DateTime(Year, 12, 31));
        done.AddParticipant(_me, Relationship.Solver);
        done.ChangeState(State.Completed, DateTime.UtcNow);
        var lockedMine = Seed(_pat, "Locked, mine", new DateTime(Year, 6, 1));
        lockedMine.AddParticipant(_me, Relationship.Solver);
        lockedMine.Lock(_pat, DateTime.UtcNow);
        var hidden = Seed(_avery, "Locked, other", new DateTime(Year, 12, 31));
        hidden.Lock(_avery, DateTime.UtcNow);

        // Waiting for me: each kind of named approver, and those who are not.
        var byMe = Seed(_me, "Created by me", new DateTime(Year, 10, 1));
        var byFunction = Seed(_avery, "Position holder", new DateTime(Year, 10, 2));
        var parent = Seed(_avery, "Parent", new DateTime(Year, 12, 31));
        var notMine = Seed(_avery, "Other in review", new DateTime(Year, 10, 5));
        var lockedFunction = Seed(_avery, "Position holder, locked", new DateTime(Year, 10, 6));
        lockedFunction.Lock(_avery, DateTime.UtcNow);
        await ctx.SaveChangesAsync(Ct);
        byFunction.SetPosition(function.Id);
        lockedFunction.SetPosition(function.Id);
        var byOwner = Seed(_avery, "Responsible Pat", new DateTime(Year, 10, 3), parent: parent, owner: _pat);
        var imSolver = Seed(_avery, "I am Solver", new DateTime(Year, 10, 4), parent: parent);
        imSolver.AddParticipant(_me, Relationship.Solver);
        foreach (var review in new[] { byMe, byFunction, byOwner, imSolver, notMine, lockedFunction })
            review.ChangeState(State.InReview, null);
        await ctx.SaveChangesAsync(Ct);

        (_late, _coworking, _informed, _lastYear, _done, _lockedMine, _hidden) =
            (late.Id, coworking.Id, informed.Id, lastYear.Id, done.Id, lockedMine.Id, hidden.Id);
        (_byMe, _byFunction, _byOwner, _imSolver, _notMine, _lockedFunction) =
            (byMe.Id, byFunction.Id, byOwner.Id, imSolver.Id, notMine.Id, lockedFunction.Id);
    }

    /// <summary>One request as the API runs it, for <paramref name="viewer"/>, a member of the department.</summary>
    private sealed class Scope : IAsyncDisposable
    {
        public required RelayContext Context { get; init; }
        public required GetMyWorkHandler MyWork { get; init; }
        public required RecordAssignmentViewHandler Views { get; init; }
        public required AssignmentRepository Repository { get; init; }
        public required AssignmentVisibilityResolver Visibility { get; init; }
        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    private Scope For(Guid viewer)
    {
        var ctx = CreateContext();
        Claim[] claims = [new(ClaimTypes.NameIdentifier, viewer.ToString()), new(Relay.Core.Extensions.RelayClaimTypes.Department, "7")];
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
            Visibility = visibility,
            MyWork = new GetMyWorkHandler(uow, visibility, directory, Substitute.For<IPersonsMapper>(), new MemoryCache(new MemoryCacheOptions())),
            Views = new RecordAssignmentViewHandler(uow, visibility),
        };
    }

    private async Task<MyWorkResponse> MyWorkAsync(Guid viewer, int year = Year)
    {
        await using var scope = For(viewer);
        return await scope.MyWork.Handle(new GetMyWorkQuery(year), Ct);
    }

    private static List<int> Ids(IEnumerable<MyWorkTaskResponse> tasks) => tasks.Select(t => t.Id).ToList();

    private async Task LogAsync(int assignmentId, Guid actor, DateTime atUtc, bool system = false, Guid? correlation = null,
        AssignmentChangeKind kind = AssignmentChangeKind.Renamed)
    {
        await using var ctx = CreateContext();
        ctx.ChangeLog.Add(new AssignmentChangeLogEntry
        {
            AssignmentId = assignmentId, ActorGuid = actor, OccurredAtUtc = atUtc, Kind = kind,
            IsSystemGenerated = system, CorrelationId = correlation ?? Guid.NewGuid(),
        });
        await ctx.SaveChangesAsync(Ct);
    }

    private async Task LockHiddenAfterAsync(Func<RelayContext, Task> before)
    {
        // The task is open to the department first, so the view, the change or the pin can happen at all.
        await using var ctx = CreateContext();
        var hidden = await ctx.Assignments.SingleAsync(a => a.Id == _hidden, Ct);
        hidden.Unlock(_avery, DateTime.UtcNow);
        await ctx.SaveChangesAsync(Ct);
        await before(ctx);
        hidden.Lock(_avery, DateTime.UtcNow);
        await ctx.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task In_progress_is_what_I_solve_or_work_on_this_year_earliest_deadline_first()
    {
        var page = await MyWorkAsync(_me);

        // Not Informed, not last year's, not a completed one, not one in review. A locked task
        // I am on is mine to see.
        Ids(page.InProgress.Items).ShouldBe([_late, _lockedMine, _coworking]);
        page.InProgress.Total.ShouldBe(3);

        Ids((await MyWorkAsync(_me, Year - 1)).InProgress.Items).ShouldBe([_lastYear]);
    }

    [Fact]
    public async Task Awaiting_me_lists_the_reviews_I_am_named_to_approve_and_none_I_may_not_open()
    {
        var page = await MyWorkAsync(_me);

        // Creator at the top; the position holder's deputy; the Responsible's deputy below it. Not a review
        // I only solve, nor someone else's. The locked one too: I am the deputy of its own
        // position holder, who keeps a locked tree.
        Ids(page.AwaitingMe.Items).ShouldBe([_byMe, _byFunction, _byOwner, _lockedFunction]);
        page.AwaitingMe.Total.ShouldBe(4);
    }

    [Theory]
    [InlineData("me")]
    [InlineData("avery")]
    [InlineData("pat")]
    [InlineData("boss")]
    public async Task Awaiting_me_follows_the_approval_rule_for_everyone(string who)
    {
        var person = who switch { "me" => _me, "avery" => _avery, "pat" => _pat, _ => _boss };
        await using var scope = For(person);
        int[] reviews = [_byMe, _byFunction, _byOwner, _imSolver, _notMine, _lockedFunction];

        var hidden = await scope.Repository.HiddenAmongAsync(reviews, await scope.Visibility.ForCallerAsync(Ct), Ct);
        var expected = new List<int>();
        foreach (var id in reviews)
            if ((await scope.Repository.GetReviewApproversAsync(id))!.People().Contains(person) && !hidden.Contains(id))
                expected.Add(id);

        var listed = (await scope.MyWork.Handle(new GetMyWorkQuery(Year), Ct)).AwaitingMe.Items;
        Ids(listed).Order().ShouldBe(expected.Order());
    }

    [Fact]
    public async Task Viewed_lists_what_I_opened_last_first_and_not_what_was_locked_away_since()
    {
        var t = DateTime.UtcNow.AddHours(-1);
        await LockHiddenAfterAsync(async ctx =>
        {
            var repository = new AssignmentRepository(ctx);
            await repository.RecordViewAsync(_me, _hidden, t.AddMinutes(3), Ct);
        });
        await using (var scope = For(_me))
        {
            await scope.Repository.RecordViewAsync(_me, _late, t, Ct);
            await scope.Repository.RecordViewAsync(_me, _coworking, t.AddMinutes(1), Ct);
            await scope.Repository.RecordViewAsync(_me, _lastYear, t.AddMinutes(2), Ct);
        }

        Ids((await MyWorkAsync(_me)).Viewed.Select(v => v.Task)).ShouldBe([_coworking, _late]);
        Ids((await MyWorkAsync(_avery)).Viewed.Select(v => v.Task)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Opening_a_task_is_noted_at_most_once_a_minute_and_only_the_newest_fifty_are_kept()
    {
        var t = DateTime.UtcNow.AddHours(-2);
        await using (var scope = For(_me))
        {
            await scope.Repository.RecordViewAsync(_me, _late, t, Ct);
            await scope.Repository.RecordViewAsync(_me, _late, t.AddSeconds(30), Ct);
        }
        await using (var ctx = CreateContext())
            (await ctx.AssignmentViews.SingleAsync(v => v.PersonGuid == _me, Ct)).LastViewedAtUtc.ShouldBe(t);

        await using (var scope = For(_me))
            await scope.Repository.RecordViewAsync(_me, _late, t.AddMinutes(2), Ct);
        await using (var ctx = CreateContext())
            (await ctx.AssignmentViews.SingleAsync(v => v.PersonGuid == _me, Ct)).LastViewedAtUtc.ShouldBe(t.AddMinutes(2));

        // 50 more tasks opened after it: the first one drops out.
        List<int> more;
        await using (var ctx = CreateContext())
        {
            var created = Enumerable.Range(0, AssignmentView.KeptPerPerson).Select(i =>
            {
                var a = Assignment.Create(_avery, $"Next {i}", "", Year, 0, null, null,
                    new DateTime(Year, 1, 1), new DateTime(Year, 12, 31), 0, DateTime.UtcNow);
                a.AssignHierarchyPath(HierarchyId.Parse($"/{100 + i}/"));
                a.AssignCode($"7 26 {100 + i}");
                a.SetPrimaryDepartment(_department);
                a.AddDepartment(_department);
                return a;
            }).ToList();
            ctx.Assignments.AddRange(created);
            await ctx.SaveChangesAsync(Ct);
            more = created.Select(a => a.Id).ToList();
        }
        await using (var scope = For(_me))
            for (var i = 0; i < more.Count; i++)
                await scope.Repository.RecordViewAsync(_me, more[i], t.AddMinutes(10 + i), Ct);

        await using (var ctx = CreateContext())
        {
            var kept = await ctx.AssignmentViews.Where(v => v.PersonGuid == _me).Select(v => v.AssignmentId).ToListAsync(Ct);
            kept.Count.ShouldBe(AssignmentView.KeptPerPerson);
            kept.ShouldNotContain(_late);
        }
    }

    [Fact]
    public async Task A_task_I_may_not_open_cannot_be_noted_as_opened()
    {
        await using var scope = For(_me);
        await Should.ThrowAsync<KeyNotFoundException>(() => scope.Views.Handle(new RecordAssignmentViewCommand(_hidden), Ct));
    }

    [Fact]
    public async Task Changed_by_me_lists_what_I_changed_myself_last_first()
    {
        var t = DateTime.UtcNow.AddDays(-30);
        await LogAsync(_coworking, _me, t);
        await LogAsync(_notMine, _me, t.AddDays(1));
        await LogAsync(_done, _me, t.AddDays(2), system: true);
        await LogAsync(_lastYear, _me, t.AddDays(3));
        await LogAsync(_late, _avery, t.AddDays(4));
        await LockHiddenAfterAsync(_ => LogAsync(_hidden, _me, t.AddDays(5)));

        // Not a change the system made in my name, not last year's, not anyone else's, not one I may no longer open.
        Ids((await MyWorkAsync(_me)).ChangedByMe.Select(c => c.Task)).ShouldBe([_notMine, _coworking]);
    }

    [Fact]
    public async Task Activity_is_what_others_did_on_my_tasks_in_the_last_two_weeks_and_nothing_dated_later()
    {
        var now = DateTime.UtcNow;
        var save = Guid.NewGuid();
        await LogAsync(_late, _avery, now.AddDays(-2), correlation: save);
        await LogAsync(_late, _avery, now.AddDays(-2), correlation: save, kind: AssignmentChangeKind.DatesChanged);
        await LogAsync(_informed, _avery, now.AddDays(-3), kind: AssignmentChangeKind.StateChanged);
        await LogAsync(_coworking, _me, now.AddDays(-1));
        await LogAsync(_coworking, _avery, now.AddDays(-1), system: true);
        await LogAsync(_late, _avery, now.AddDays(-GetMyWorkHandler.ActivityDays - 1));
        await LogAsync(_notMine, _avery, now.AddDays(-1));
        await LogAsync(_late, _avery, now.AddDays(3));
        await using (var ctx = CreateContext())
        {
            ctx.Comments.AddRange(
                new Comment { AssignmentId = _coworking, AuthorGuid = _avery, DateCreated = DateTime.Now.AddDays(-1), Text = "<p>Done &amp; <b>sent</b></p>" },
                new Comment { AssignmentId = _coworking, AuthorGuid = _me, DateCreated = DateTime.Now.AddHours(-1), Text = "<p>Thanks</p>" },
                new Comment { AssignmentId = _late, AuthorGuid = _avery, DateCreated = DateTime.Now.AddDays(-30), Text = "<p>Old</p>" },
                new Comment { AssignmentId = _notMine, AuthorGuid = _avery, DateCreated = DateTime.Now.AddHours(-1), Text = "<p>Other</p>" },
                new Comment { AssignmentId = _late, AuthorGuid = _avery, DateCreated = DateTime.Now.AddDays(22), Text = "<p>Z budoucnosti</p>" });
            await ctx.SaveChangesAsync(Ct);
        }

        var activity = (await MyWorkAsync(_me)).Activity;

        activity.Select(a => (a.Task.Id, a.Comment, string.Join(",", a.Kinds))).ShouldBe(
        [
            (_coworking, "Done & sent", ""),
            (_late, null, "Renamed,DatesChanged"),
            (_informed, null, "StateChanged"),
        ]);
        activity.ShouldAllBe(a => a.Actor.Guid == _avery.ToString());
    }

    [Fact]
    public async Task Pinned_are_the_years_pins_I_may_still_open()
    {
        await LockHiddenAfterAsync(async ctx =>
        {
            var me = await ctx.People.Include(p => p.PinnedAssignments).SingleAsync(p => p.GUID == _me, Ct);
            me.PinnedAssignments.AddRange(await ctx.Assignments.Where(a => a.Id == _hidden || a.Id == _late || a.Id == _lastYear).ToListAsync(Ct));
            await ctx.SaveChangesAsync(Ct);
        });

        Ids((await MyWorkAsync(_me)).Pinned).ShouldBe([_late]);
    }

    [Theory]
    [InlineData("<p>Short</p>", "Short")]
    [InlineData("<p>a&nbsp;b</p><ul><li>c</li></ul>", "a b c")]
    public void A_comment_is_shown_as_plain_text(string html, string text)
        => GetMyWorkHandler.PlainStart(html).ShouldBe(text);
}
