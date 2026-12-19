using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Common;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Contracts.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Persons.Models;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Auditing;

/// <summary>
/// History keeps people by name as they were at the change: the old and new Responsible and anyone
/// who left a role are written with their AD name, so the record still reads right after the
/// person has left AD. A person AD does not know is stored without a name (read-time fallback).
/// </summary>
public sealed class HistoryNameSnapshotTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _actor = Guid.NewGuid();
    private readonly Guid _oldOwner = Guid.NewGuid();
    private readonly Guid _newOwner = Guid.NewGuid();
    private readonly Guid _solver = Guid.NewGuid();
    private readonly Guid _newSolver = Guid.NewGuid();
    private int _id;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        foreach (var g in new[] { _actor, _oldOwner, _newOwner, _solver, _newSolver })
            ctx.People.Add(new Person { GUID = g });
        var department = new Department { Code = 12, DepartmentName = "U", Abbreviation = "U" };
        ctx.Departments.Add(department);
        await ctx.SaveChangesAsync(ct);

        var root = Node("/1/", "12 26 001", null, department.Id, _actor);
        ctx.Assignments.Add(root);
        await ctx.SaveChangesAsync(ct);
        var a = Node("/1/1/", "12 26 001 01", root.Id, department.Id, _oldOwner);
        a.AddParticipant(_solver, Relationship.Solver);
        ctx.Assignments.Add(a);
        await ctx.SaveChangesAsync(ct);
        _id = a.Id;
    }

    [Fact]
    public async Task The_Responsible_and_a_leaving_Solver_are_stored_by_name()
    {
        await Edit(newOwner: _newOwner, solver: _newSolver);

        await using var read = CreateContext();
        var fields = (await read.ChangeLog.Where(e => e.AssignmentId == _id).ToListAsync(TestContext.Current.CancellationToken))
            .SelectMany(e => e.Fields).ToList();

        var owner = fields.Single(f => f.Field == AuditFieldKeys.Responsible);
        (owner.FromLabel, owner.ToLabel).ShouldBe((Name(_oldOwner), Name(_newOwner)));

        fields.ShouldContain(f => f.Field == "Solver" && f.From == _solver.ToString() && f.FromLabel == Name(_solver));
        // The new Solver is labelled from AD too: the request no longer carries a name the client could fake.
        fields.ShouldContain(f => f.Field == "Solver" && f.To == _newSolver.ToString() && f.ToLabel == Name(_newSolver));
    }

    [Fact]
    public void An_old_client_that_still_sends_commonName_is_not_rejected_and_the_name_is_ignored()
    {
        var json = $$"""{"guid":"{{_newSolver}}","commonName":"Fake Name","role":4}""";
        var add = System.Text.Json.JsonSerializer.Deserialize<AddPersonRequest>(json,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        add.ShouldNotBeNull().Guid.ShouldBe(_newSolver);
    }

    [Fact]
    public async Task A_person_AD_does_not_know_is_stored_without_a_name()
    {
        await Edit(newOwner: _newOwner, solver: _solver, unknown: _oldOwner);

        await using var read = CreateContext();
        var owner = (await read.ChangeLog.Where(e => e.AssignmentId == _id).ToListAsync(TestContext.Current.CancellationToken))
            .SelectMany(e => e.Fields).Single(f => f.Field == AuditFieldKeys.Responsible);
        (owner.FromLabel, owner.ToLabel).ShouldBe((null, Name(_newOwner)));
    }

    private static string Name(Guid g) => $"Person {g.ToString()[..8]}";

    /// <summary>The Responsible changed, then the Solver replaced when it is someone else: two inline edits.</summary>
    private async Task Edit(Guid newOwner, Guid solver, Guid? unknown = null)
    {
        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Arg.Any<Guid>()).Returns(c => c.Arg<Guid>() == unknown
            ? new DirectoryPerson { Guid = c.Arg<Guid>().ToString(), Email = "Not Found", DisplayName = "" }
            : new DirectoryPerson { Guid = c.Arg<Guid>().ToString(), Email = "x@example.test", DisplayName = Name(c.Arg<Guid>()) + " - Example Org" });
        var mapper = Substitute.For<IPersonsMapper>();
        mapper.ToPersonDto(Arg.Any<DirectoryPerson>())
            .Returns(c => new PersonDto { Guid = c.Arg<DirectoryPerson>()!.Guid, DisplayName = c.Arg<DirectoryPerson>()!.DisplayName.Replace(" - Example Org", "") });

        var owner = new PatchAssignmentCommand(_id, new PatchAssignmentRequest { ResponsibleGuid = new(_oldOwner, newOwner) });
        await InlineEdits.SendAsync(Fixture.ConnectionString, _actor, owner, directory: directory, mapper: mapper);
        if (solver != _solver)
            await InlineEdits.SendAsync(Fixture.ConnectionString, _actor, new SetAssignmentSolverCommand(_id, solver), directory: directory, mapper: mapper);
    }

    private Assignment Node(string path, string code, int? parentId, int departmentId, Guid owner)
    {
        var a = Assignment.Create(_actor, "Task " + code, "", 2026, 0, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow, responsibleGuid: owner);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(departmentId);
        return a;
    }
}
