using Microsoft.EntityFrameworkCore;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// Number allocation after the 2026-11-04 stress test: numbers come from the live codes (what
/// IX_Assignments_Code checks), reservations count only in their own year, and a full year is a
/// typed exception instead of a bare one.
/// </summary>
public sealed class NumberAllocationTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _creator = Guid.NewGuid();
    private int _departmentA, _departmentB;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();
        var a = new Department { Code = 5, DepartmentName = "A", Abbreviation = "A" };
        var b = new Department { Code = 9, DepartmentName = "B", Abbreviation = "B" };
        ctx.Departments.AddRange(a, b);
        ctx.People.Add(new Person { GUID = _creator });
        await ctx.SaveChangesAsync();
        _departmentA = a.Id;
        _departmentB = b.Id;
    }

    private Assignment New(string code, string path, int? parentId, int primaryDepartmentId)
    {
        var a = Assignment.Create(_creator, code, "", 2026, path.Count(c => c == '/') - 1, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(primaryDepartmentId);
        return a;
    }

    private async Task AddAsync(params Assignment[] assignments)
    {
        await using var ctx = CreateContext();
        ctx.Assignments.AddRange(assignments);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Root_number_of_a_transferred_root_is_taken()
    {
        // "5 26 001" now belongs to department B (transferred, kept its code); department A must not reuse 1.
        await AddAsync(New("5 26 001", "/1/", null, _departmentB), New("5 26 002", "/2/", null, _departmentA));

        await using var ctx = CreateContext();
        (await new AssignmentRepository(ctx).GetFirstUnusedPrimaryNumberAsync(2026, _departmentA)).ShouldBe(3);
    }

    [Fact]
    public async Task Sub_numbers_count_every_live_code_one_segment_deeper()
    {
        int parentId;
        await using (var ctx = CreateContext())
        {
            var parent = New("5 26 003", "/1/", null, _departmentA);
            var other = New("5 26 004", "/2/", null, _departmentA);
            ctx.Assignments.AddRange(parent, other);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            parentId = parent.Id;
            // Moved under another parent but kept its code; and a grandchild, which is one level too deep.
            ctx.Assignments.AddRange(
                New("5 26 003 001", "/2/1/", other.Id, _departmentA),
                New("5 26 003 001 002", "/2/1/1/", other.Id, _departmentA));
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var ctx = CreateContext())
        {
            var repo = new AssignmentRepository(ctx);
            (await repo.GetNumbersUnderCodeAsync("5 26 003")).ShouldBe([1]);
            // The old rule only looked at the parent's own children, and it has none: it handed out 001 again.
            (await ctx.Assignments.CountAsync(x => x.ParentId == parentId, TestContext.Current.CancellationToken)).ShouldBe(0);
        }
    }

    [Fact]
    public async Task Reservations_block_only_their_own_year()
    {
        await using (var ctx = CreateContext())
        {
            ctx.ReservedNumbers.AddRange(
                new ReservedNumber { ReservationId = Guid.NewGuid(), DepartmentId = _departmentA, OwnerId = _creator, Number = 1, Year = 2025 },
                new ReservedNumber { ReservationId = Guid.NewGuid(), DepartmentId = _departmentA, OwnerId = _creator, Number = 2, Year = 2026 });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var ctx = CreateContext())
        {
            var repo = new AssignmentRepository(ctx);
            (await repo.GetFirstUnusedPrimaryNumberAsync(2026, _departmentA)).ShouldBe(1);
            (await repo.GetFirstUnusedPrimaryNumberAsync(2025, _departmentA)).ShouldBe(2);
        }
    }

    [Fact]
    public async Task Full_year_throws_numbers_exhausted()
    {
        await using (var ctx = CreateContext())
        {
            for (short n = 1; n <= 999; n++)
                ctx.ReservedNumbers.Add(new ReservedNumber
                    { ReservationId = Guid.NewGuid(), DepartmentId = _departmentA, OwnerId = _creator, Number = n, Year = 2026 });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var ctx = CreateContext())
        {
            var ex = await Should.ThrowAsync<AssignmentNumbersExhaustedException>(
                () => new AssignmentRepository(ctx).GetFirstUnusedPrimaryNumberAsync(2026, _departmentA));
            ex.DepartmentCode.ShouldBe(5);
            ex.Year.ShouldBe(2026);
        }
    }
}
