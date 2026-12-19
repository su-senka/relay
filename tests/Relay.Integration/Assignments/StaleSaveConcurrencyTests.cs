using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Persons.Mapping;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// a change that lives only in child rows (people, departments) still checks
/// and bumps the assignment's RowVersion, so a save from a stale version is refused instead of
/// silently undoing a newer one. Pins are no change of the assignment and leave the version alone.
/// </summary>
public sealed class StaleSaveConcurrencyTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _first = Guid.NewGuid();
    private readonly Guid _second = Guid.NewGuid();
    private int _id, _otherDepartmentId;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var department = new Department { Code = 7, DepartmentName = "U", Abbreviation = "U" };
        var other = new Department { Code = 8, DepartmentName = "Other", Abbreviation = "O" };
        ctx.Departments.AddRange(department, other);
        ctx.People.AddRange(new Person { GUID = _owner }, new Person { GUID = _first }, new Person { GUID = _second });
        await ctx.SaveChangesAsync(ct);

        var a = Assignment.Create(_owner, "Task", "", 2026, 0, null, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow, responsibleGuid: _owner);
        a.AssignHierarchyPath(HierarchyId.Parse("/1/"));
        a.AssignCode("7 26 001");
        a.SetPrimaryDepartment(department.Id);
        ctx.Assignments.Add(a);
        await ctx.SaveChangesAsync(ct);

        (_id, _otherDepartmentId) = (a.Id, other.Id);
    }

    [Fact]
    public async Task Two_people_only_saves_from_the_same_version_the_second_is_refused()
    {
        var stale = await Version();

        await AddInformed(_first);
        await Should.ThrowAsync<DbUpdateConcurrencyException>(() => SaveFrom(stale, a => a.AssignPerson(_second, Relationship.Informed, "Person")));

        (await Informed()).ShouldBe([_first]);
    }

    [Fact]
    public async Task A_people_only_edit_bumps_the_version_returns_it_and_stamps_who()
    {
        var before = await Version();

        var returned = await AddInformed(_first);

        var after = await Version();
        after.ShouldNotBe(before);
        returned.ShouldBe(after);

        await using var read = CreateContext();
        (await read.Assignments.Where(x => x.Id == _id).Select(x => x.LastModifiedByGuid)
            .SingleAsync(TestContext.Current.CancellationToken)).ShouldBe(_owner);

        await AddInformed(_second);
        (await Informed()).ShouldBe([_first, _second], ignoreOrder: true);
    }

    [Fact]
    public async Task Sharing_from_a_stale_version_is_refused()
    {
        var stale = await Version();
        await AddInformed(_first);

        await using var ctx = CreateAuditingContext(_owner);
        var a = await ctx.Assignments.Include(x => x.AssignmentDepartments)
            .SingleAsync(x => x.Id == _id, TestContext.Current.CancellationToken);
        ctx.Entry(a).Property(x => x.RowVersion).OriginalValue = stale;
        a.Share(_otherDepartmentId, "Other");

        await Should.ThrowAsync<DbUpdateConcurrencyException>(() => ctx.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Pinning_leaves_the_version_alone()
    {
        var before = await Version();

        await using (var ctx = CreateAuditingContext(_owner))
        {
            var a = await ctx.Assignments.Include(x => x.PinnedBy)
                .SingleAsync(x => x.Id == _id, TestContext.Current.CancellationToken);
            a.PinnedBy.Add(await ctx.People.SingleAsync(p => p.GUID == _owner, TestContext.Current.CancellationToken));
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        (await Version()).ShouldBe(before);
    }

    private Task<byte[]> AddInformed(Guid person)
        => InlineEdits.SendAsync(Fixture.ConnectionString, _owner, new AddAssignmentPersonCommand(_id, person, Relationship.Informed));

    /// <summary>A save that started from <paramref name="rowVersion"/>, as a request that read the task before another one saved.</summary>
    private async Task SaveFrom(byte[] rowVersion, Action<Assignment> change)
    {
        await using var ctx = CreateAuditingContext(_owner);
        var a = await ctx.Assignments.Include(x => x.AssignmentPeople)
            .SingleAsync(x => x.Id == _id, TestContext.Current.CancellationToken);
        ctx.Entry(a).Property(x => x.RowVersion).OriginalValue = rowVersion;
        change(a);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<byte[]> Version()
    {
        await using var read = CreateContext();
        return await read.Assignments.Where(x => x.Id == _id).Select(x => x.RowVersion)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<Guid>> Informed()
    {
        await using var read = CreateContext();
        return await read.AssignmentPeople
            .Where(p => p.AssignmentId == _id && p.Relationship == Relationship.Informed)
            .Select(p => p.PersonGuid)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private readonly AuditContext _auditContext = new();

    private RelayContext CreateAuditingContext(Guid actor)
    {
        var currentUser = Substitute.For<ICurrentUserAccessor>();
        currentUser.UserId.Returns(actor);
        var options = new DbContextOptionsBuilder<RelayContext>()
            .UseSqlServer(Fixture.ConnectionString, o => o.UseHierarchyId())
            .AddInterceptors(new AuditSaveChangesInterceptor(currentUser, _auditContext))
            .Options;
        return new RelayContext(options);
    }
}
