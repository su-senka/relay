using System.Security.Claims;
using FluentValidation;
using Relay.Core.Common.Messaging;
using Department = Relay.Core.Domain.Entities.Department;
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
using Relay.Core.Features.Assignments.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;
using Relay.Core.Features.Assignments.Models;
using Relay.Core.Features.Assignments.Queries.ListAssignments;
using Relay.Core.Features.Teams;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Departments.Authorization;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// "Teams": kept by a department's admins, seen by its people and its
/// members, never by anyone else; a team filters lists by who solves or works on a task.
/// </summary>
public sealed class TeamTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private const int Year = 2026;

    private readonly Guid _admin = Guid.NewGuid();
    private readonly Guid _member = Guid.NewGuid();
    private readonly Guid _outsider = Guid.NewGuid();
    private readonly Guid _guestMember = Guid.NewGuid();
    private readonly Guid _neverSignedIn = Guid.NewGuid();
    private readonly Guid _colleague = Guid.NewGuid();

    private int _department, _otherDepartment;
    private int _solved, _coworked, _informed, _nobodys, _closed;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();

        var admin = new Person { GUID = _admin };
        var department = new Department { Code = 1000, DepartmentName = "Three two", Abbreviation = "TD", Admins = [admin] };
        var other = new Department { Code = 7, DepartmentName = "Sedm", Abbreviation = "S" };
        ctx.Departments.AddRange(department, other);
        ctx.People.AddRange(admin, new Person { GUID = _member }, new Person { GUID = _outsider },
            new Person { GUID = _guestMember }, new Person { GUID = _colleague });
        await ctx.SaveChangesAsync(Ct);
        (_department, _otherDepartment) = (department.Id, other.Id);

        var next = 0;
        Assignment Seed(string name, Guid person, Relationship role, DateTime due, State state = State.Ongoing)
        {
            next++;
            var a = Assignment.Create(_admin, name, "", Year, 0, null, null, new DateTime(Year, 1, 1), due, 0, DateTime.UtcNow);
            a.AssignHierarchyPath(HierarchyId.Parse($"/{next}/"));
            a.AssignCode($"1000 26 {next:000}");
            a.SetPrimaryDepartment(department.Id);
            a.AddDepartment(department.Id);
            a.AddParticipant(person, role);
            if (state != State.Ongoing)
                a.ChangeState(state, DateTime.UtcNow);
            ctx.Assignments.Add(a);
            return a;
        }

        var solved = Seed("Member solves", _member, Relationship.Solver, new DateTime(Year, 3, 1));
        var coworked = Seed("Spolupracuje host", _guestMember, Relationship.Coworker, new DateTime(Year, 12, 31));
        var informed = Seed("Member only informed", _member, Relationship.Informed, new DateTime(Year, 12, 31));
        var nobodys = Seed("Colleague outside the team", _colleague, Relationship.Solver, new DateTime(Year, 12, 31));
        var closed = Seed("Member's completed", _member, Relationship.Solver, new DateTime(Year, 12, 31), State.Completed);
        await ctx.SaveChangesAsync(Ct);
        (_solved, _coworked, _informed, _nobodys, _closed) = (solved.Id, coworked.Id, informed.Id, nobodys.Id, closed.Id);
    }

    /// <summary>One request as the API runs it, for a caller whose department claim is <paramref name="departmentCode"/>.</summary>
    private sealed class Scope : IAsyncDisposable
    {
        public required RelayContext Context { get; init; }
        public required TeamCommandHandler Commands { get; init; }
        public required TeamQueryHandler Queries { get; init; }
        public required TeamAuthorizer Authorizer { get; init; }
        public required TeamAccess Access { get; init; }
        public required AssignmentRepository Assignments { get; init; }
        public required AssignmentVisibilityResolver Visibility { get; init; }
        public required ICurrentUserPrincipal Principal { get; init; }
        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    private Scope As(Guid caller, int departmentCode)
    {
        var ctx = CreateContext();
        Claim[] claims = [new(ClaimTypes.NameIdentifier, caller.ToString()), new(Relay.Core.Extensions.RelayClaimTypes.Department, departmentCode.ToString())];
        var principal = Substitute.For<ICurrentUserPrincipal>();
        principal.Principal.Returns(new ClaimsPrincipal(new ClaimsIdentity(claims, "test")));

        var repository = new AssignmentRepository(ctx);
        var uow = new UnitOfWork(ctx, repository,
            Substitute.For<IAttachmentsRepository>(), Substitute.For<ICategoriesRepository>(), Substitute.For<ISectionsRepository>(),
            Substitute.For<ICommentsRepo>(), Substitute.For<IPositionsRepository>(),
            new PeopleRepository(ctx, NullLogger<PeopleRepository>.Instance), Substitute.For<IReservationsRepository>(),
            Substitute.For<ITagRepository>(), new DepartmentsRepository(ctx), Substitute.For<INotificationSettingsRepository>(),
            Substitute.For<INotificationRepository>(), Substitute.For<IProfilePhotoRepository>());
        var teams = new TeamRepository(ctx);
        var access = new TeamAccess(principal, new DepartmentAuthorizationService(uow), uow, teams);
        var visibility = new AssignmentVisibilityResolver(principal, uow);
        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Arg.Any<Guid>()).Returns(new DirectoryPerson { Email = "Not Found" });

        return new Scope
        {
            Context = ctx,
            Assignments = repository,
            Visibility = visibility,
            Principal = principal,
            Access = access,
            Commands = new TeamCommandHandler(teams, uow, access),
            Queries = new TeamQueryHandler(teams, access, visibility, directory, Substitute.For<IPersonsMapper>(), new MemoryCache(new MemoryCacheOptions())),
            Authorizer = new TeamAuthorizer(access),
        };
    }

    private Scope AsAdmin() => As(_admin, 1000);

    /// <summary>"Facilities" in 1000 with four people, one who never signed in and one from another department; a repeat is one member.</summary>
    private async Task<int> BafAsync()
    {
        await using var scope = AsAdmin();
        var create = new CreateTeamCommand(_department, "  Facilities ", "Security and facilities", [_admin, _member, _member, _guestMember, _neverSignedIn]);
        (await scope.Authorizer.AuthorizeAsync(create, Ct)).IsAuthorized.ShouldBeTrue();
        return await scope.Commands.Handle(create, Ct);
    }

    [Fact]
    public async Task An_admin_makes_a_team_the_people_of_the_Department_see_and_nobody_else()
    {
        var baf = await BafAsync();

        await using (var scope = As(_member, 1000))
        {
            var seen = await scope.Queries.Handle(new ListDepartmentTeamsQuery(_department), Ct);
            seen.Single().ShouldSatisfyAllConditions(
                g => g.Name.ShouldBe("Facilities"),
                g => g.MemberCount.ShouldBe(4),
                g => g.Description.ShouldBe("Security and facilities"));
            var page = await scope.Queries.Handle(new GetTeamQuery(baf, Year), Ct);
            page.CanManage.ShouldBeFalse();
            page.Members.Select(m => m.Person.Guid).Order().ShouldBe(new[] { _admin, _member, _guestMember, _neverSignedIn }.Select(g => g.ToString()).Order());
        }

        // A member from another department sees the team they are in, not the department's others.
        await using (var scope = AsAdmin())
            await scope.Commands.Handle(new CreateTeamCommand(_department, "Other", null), Ct);
        await using (var scope = As(_guestMember, 7))
            (await scope.Queries.Handle(new ListDepartmentTeamsQuery(_department), Ct)).Select(g => g.Name).ShouldBe(["Facilities"]);

        await using (var scope = As(_outsider, 7))
        {
            (await scope.Queries.Handle(new ListDepartmentTeamsQuery(_department), Ct)).ShouldBeEmpty();
            await Should.ThrowAsync<KeyNotFoundException>(() => scope.Queries.Handle(new GetTeamQuery(baf, Year), Ct));
            (await scope.Queries.Handle(new ListTeamsQuery(_member), Ct)).ShouldBeEmpty();
        }

        // Someone who had never signed in got their row with the team.
        await using (var ctx = CreateContext())
            (await ctx.People.AnyAsync(p => p.GUID == _neverSignedIn, Ct)).ShouldBeTrue();
    }

    [Fact]
    public async Task Only_the_Departments_admins_keep_its_teams()
    {
        var baf = await BafAsync();

        await using (var scope = As(_member, 1000))
        {
            (await scope.Authorizer.AuthorizeAsync(new CreateTeamCommand(_department, "Mine", null), Ct)).IsAuthorized.ShouldBeFalse();
            (await scope.Authorizer.AuthorizeAsync(new UpdateTeamCommand(baf, "Renamed", null), Ct)).IsAuthorized.ShouldBeFalse();
            (await scope.Authorizer.AuthorizeAsync(new UpdateTeamCommand(baf, "Facilities", null, [_outsider]), Ct)).IsAuthorized.ShouldBeFalse();
            (await scope.Authorizer.AuthorizeAsync(new DeleteTeamCommand(baf), Ct)).IsAuthorized.ShouldBeFalse();
        }

        // Outside the department the team is not there at all.
        await using (var scope = As(_outsider, 7))
            await Should.ThrowAsync<KeyNotFoundException>(() => scope.Authorizer.AuthorizeAsync(new DeleteTeamCommand(baf), Ct));

        await using (var scope = AsAdmin())
            (await scope.Authorizer.AuthorizeAsync(new DeleteTeamCommand(baf), Ct)).IsAuthorized.ShouldBeTrue();
    }

    [Fact]
    public async Task A_name_is_unique_in_its_Department_whatever_the_case()
    {
        var baf = await BafAsync();
        await using var scope = AsAdmin();

        var dup = await Should.ThrowAsync<ValidationException>(() => scope.Commands.Handle(new CreateTeamCommand(_department, "facilities", null), Ct));
        dup.Errors.Single().ErrorMessage.ShouldBe("The department already has a team with this name.");

        var other = await scope.Commands.Handle(new CreateTeamCommand(_department, "Support desk", null), Ct);
        await Should.ThrowAsync<ValidationException>(() => scope.Commands.Handle(new UpdateTeamCommand(other, "Facilities", null), Ct));
        await scope.Commands.Handle(new UpdateTeamCommand(baf, "Facilities", "New description"), Ct);

        (await new CreateTeamCommandValidator().ValidateAsync(new CreateTeamCommand(_department, "  ", null), Ct)).Errors
            .Single().ErrorMessage.ShouldBe("Fill in the team name.");
    }

    [Fact]
    public async Task A_team_filters_the_list_by_who_solves_or_works_on_a_task()
    {
        var baf = await BafAsync();
        await using var scope = As(_member, 1000);
        var visibility = await scope.Visibility.ForDepartmentAsync(_department, Ct);

        var listed = await scope.Assignments.GetPrimaryByYearWithIncludesAsync(new AssignmentGridFilters
        {
            DepartmentId = _department, Year = Year, TeamId = baf, IncludeSubAssignments = true, Take = 50,
        }, visibility);

        // Not where a member is only Informed, not someone else's; closed ones too, as the state filter decides.
        listed.Items.Select(i => i.Assignment.Id).Order().ShouldBe(new[] { _solved, _coworked, _closed }.Order());

        var personal = await scope.Assignments.GetPersonalAssignments(new PersonalAssignmentsFilter
        {
            PersonGuid = _member, YearFilter = Year, TeamId = baf, IncludeSubAssignments = true, Take = 50,
        });
        personal.Items.Select(i => i.Id).Order().ShouldBe(new[] { _solved, _closed }.Order());
    }

    [Fact]
    public async Task Filtering_by_a_team_the_caller_may_not_see_is_not_found()
    {
        var baf = await BafAsync();
        RequestHandlerDelegate<ListAssignmentsResponse> next = _ => Task.FromResult(new ListAssignmentsResponse([], 0));
        var query = new ListAssignmentsQuery(new ListAssignmentsRequest { DepartmentId = _department, Year = Year, TeamId = baf });

        await using (var scope = As(_outsider, 7))
            await Should.ThrowAsync<KeyNotFoundException>(() =>
                new TeamFilterAccessBehavior<ListAssignmentsQuery, ListAssignmentsResponse>(scope.Access).Handle(query, next, Ct));

        await using (var scope = As(_guestMember, 7))
            await new TeamFilterAccessBehavior<ListAssignmentsQuery, ListAssignmentsResponse>(scope.Access).Handle(query, next, Ct);
    }

    [Fact]
    public async Task The_team_page_counts_each_members_open_work_in_its_Department()
    {
        var baf = await BafAsync();
        await using var scope = As(_member, 1000);

        var members = (await scope.Queries.Handle(new GetTeamQuery(baf, Year), Ct)).Members.ToDictionary(m => m.Person.Guid);

        // Informed and a completed task do not count; the deadline on 1 March is past.
        (members[_member.ToString()].Open, members[_member.ToString()].Overdue).ShouldBe((1, 1));
        (members[_guestMember.ToString()].Open, members[_guestMember.ToString()].Overdue).ShouldBe((1, 0));
        (members[_admin.ToString()].Open, members[_admin.ToString()].Overdue).ShouldBe((0, 0));
        (await scope.Queries.Handle(new GetTeamQuery(baf, Year - 1), Ct)).Members.ShouldAllBe(m => m.Open == 0);
    }

    [Fact]
    public async Task Changing_the_members_or_deleting_the_team_leaves_tasks_as_they_are()
    {
        var baf = await BafAsync();
        await using (var scope = AsAdmin())
        {
            // Exactly the members sent: one gone, one new, the others kept as they were added.
            await scope.Commands.Handle(new UpdateTeamCommand(baf, "Facilities", "Description", [_admin, _guestMember, _neverSignedIn, _colleague]), Ct);
            var after = await scope.Queries.Handle(new GetTeamQuery(baf, Year), Ct);
            after.Members.Select(m => m.Person.Guid).Order().ShouldBe(new[] { _admin, _guestMember, _neverSignedIn, _colleague }.Select(g => g.ToString()).Order());
            // Without members only the name and description change.
            await scope.Commands.Handle(new UpdateTeamCommand(baf, "Facilities", null), Ct);
            (await scope.Queries.Handle(new GetTeamQuery(baf, Year), Ct)).MemberCount.ShouldBe(4);
            await scope.Commands.Handle(new DeleteTeamCommand(baf), Ct);
        }

        await using var ctx = CreateContext();
        (await ctx.Teams.AnyAsync(Ct)).ShouldBeFalse();
        (await ctx.TeamMembers.AnyAsync(Ct)).ShouldBeFalse();
        (await ctx.AssignmentPeople.CountAsync(p => p.PersonGuid == _member, Ct)).ShouldBe(3);
    }

    [Fact]
    public async Task A_team_joins_Coworker_in_one_save_leaving_out_who_holds_another_role()
    {
        var baf = await BafAsync();
        var command = new AddTeamToAssignmentCommand(_solved, baf, Relationship.Coworker);
        Task<AddedTeam> Add() => InlineEdits.RunAsync(Fixture.ConnectionString, _member,
            (session, ctx) => new AddTeamToAssignmentHandler(session, new TeamRepository(ctx)).Handle(command, Ct));

        var first = await Add();

        // The member who solves the task stays Solver; the other three join as individuals.
        first.Added.ShouldBe(3);
        first.Skipped.ShouldHaveSingleItem().ShouldStartWith("Unknown user (");
        await using (var ctx = CreateContext())
        {
            (await ctx.AssignmentPeople.Where(p => p.AssignmentId == _solved && p.Relationship == Relationship.Coworker)
                .Select(p => p.PersonGuid).ToListAsync(Ct)).Order().ShouldBe(new[] { _admin, _guestMember, _neverSignedIn }.Order());
            (await ctx.ChangeLog.Where(e => e.AssignmentId == _solved).Select(e => e.CorrelationId).Distinct().CountAsync(Ct)).ShouldBe(1);
        }

        // Again: nothing new, nothing saved, the Solver still named.
        var again = await Add();
        (again.Added, again.Skipped.Count).ShouldBe((0, 1));
        again.RowVersion.ShouldBe(first.RowVersion);

        await Should.ThrowAsync<ValidationException>(() => InlineEdits.RunAsync(Fixture.ConnectionString, _member,
            (session, ctx) => new AddTeamToAssignmentHandler(session, new TeamRepository(ctx))
                .Handle(command with { Role = Relationship.Solver }, Ct)));
    }

    [Fact]
    public async Task Adding_a_team_needs_the_task_editable_and_the_team_seen()
    {
        var baf = await BafAsync();
        var command = new AddTeamToAssignmentCommand(_solved, baf, Relationship.Coworker);

        await using (var scope = As(_outsider, 7))
        {
            var edits = Substitute.For<IAssignmentAuthorizationService>();
            edits.CanEditAssignmentAsync(_solved, Arg.Any<ClaimsPrincipal>()).Returns(true);
            await Should.ThrowAsync<KeyNotFoundException>(() =>
                new AddTeamToAssignmentAuthorizer(scope.Principal, edits, scope.Access).AuthorizeAsync(command, Ct));
        }

        await using (var scope = As(_member, 1000))
        {
            var edits = Substitute.For<IAssignmentAuthorizationService>();
            (await new AddTeamToAssignmentAuthorizer(scope.Principal, edits, scope.Access).AuthorizeAsync(command, Ct)).IsAuthorized.ShouldBeFalse();
            edits.CanEditAssignmentAsync(_solved, Arg.Any<ClaimsPrincipal>()).Returns(true);
            (await new AddTeamToAssignmentAuthorizer(scope.Principal, edits, scope.Access).AuthorizeAsync(command, Ct)).IsAuthorized.ShouldBeTrue();
        }
    }
}
