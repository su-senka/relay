using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using Relay.Core.Common;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Reservations.Contracts;
using Relay.Core.Features.Reservations.Queries.GetReservedNumbers;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Reservations;

/// <summary>The reservation list keeps a locked task's number but not its name (SEC-06).</summary>
public sealed class ReservedNumbersVisibilityTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _lockOwner = Guid.NewGuid();
    private readonly Guid _outsider = Guid.NewGuid();
    private readonly Guid _admin = Guid.NewGuid();
    private int _department, _locked, _open;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();
        var department = new Department { Code = 1000, DepartmentName = "A", Abbreviation = "A" };
        ctx.Departments.Add(department);
        ctx.People.AddRange(new Person { GUID = _lockOwner }, new Person { GUID = _outsider }, new Person { GUID = _admin });
        await ctx.SaveChangesAsync(ct);
        department.Admins.Add(await ctx.People.SingleAsync(p => p.GUID == _admin, ct));
        _department = department.Id;

        var locked = Node("Secret task", "1000 26 001", "/1/");
        locked.Lock(_lockOwner, DateTime.UtcNow);
        var open = Node("Open task", "1000 26 002", "/2/");
        ctx.Assignments.AddRange(locked, open);
        await ctx.SaveChangesAsync(ct);
        (_locked, _open) = (locked.Id, open.Id);

        ctx.ReservedNumbers.AddRange(
            new ReservedNumber { DepartmentId = _department, Year = 2026, Number = 1, OwnerId = _lockOwner, AssignmentId = _locked },
            new ReservedNumber { DepartmentId = _department, Year = 2026, Number = 2, OwnerId = _lockOwner, AssignmentId = _open });
        await ctx.SaveChangesAsync(ct);
    }

    private Assignment Node(string name, string code, string path)
    {
        var a = Assignment.Create(_lockOwner, name, "", 2026, 1, null, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(_department);
        a.AddDepartment(_department);
        return a;
    }

    private async Task<IReadOnlyList<ReservationResponse>> ReadAs(Guid user)
    {
        await using var ctx = CreateContext();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, user.ToString()), new Claim(Relay.Core.Extensions.RelayClaimTypes.Department, "1000")], "test"));
        var current = Substitute.For<ICurrentUserPrincipal>();
        current.Principal.Returns(principal);

        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.Returns(new AssignmentRepository(ctx));
        uow.DepartmentRepository.Returns(new DepartmentsRepository(ctx));
        uow.ReservationsRepository.Returns(new ReservationsRepository(ctx));

        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Arg.Any<Guid>()).Returns(new DirectoryPerson { DisplayName = "X" });
        var mapper = Substitute.For<IPersonsMapper>();
        mapper.ToPersonDto(Arg.Any<DirectoryPerson>()).Returns(new PersonDto { DisplayName = "X" });

        var handler = new GetReservedNumbersHandler(uow, mapper, directory, new AssignmentVisibilityResolver(current, uow));
        return await handler.Handle(new GetReservedNumbersQuery(_department, 2026), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task An_outsider_gets_the_number_of_a_locked_task_but_not_its_name()
    {
        var rows = await ReadAs(_outsider);

        var l = rows.Single(r => r.Number == 1);
        l.AssignmentId.ShouldBe(_locked);
        l.AssignmentName.ShouldBe("");
        rows.Single(r => r.Number == 2).AssignmentName.ShouldBe("Open task");
    }

    [Fact]
    public async Task A_department_admin_gets_both_names()
    {
        var rows = await ReadAs(_admin);

        rows.Single(r => r.Number == 1).AssignmentName.ShouldBe("Secret task");
        rows.Single(r => r.Number == 2).AssignmentName.ShouldBe("Open task");
    }
}
