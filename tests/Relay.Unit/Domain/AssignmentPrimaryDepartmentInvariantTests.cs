using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Auditing;

namespace Relay.Unit.Domain;

public sealed class AssignmentPrimaryDepartmentInvariantTests
{
    private static Assignment New() => Assignment.Create(
        Guid.NewGuid(), "A", "", 2026, 1, null, null,
        new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow, Priority.Normal);

    [Fact]
    public void SetPrimaryDepartment_AddsThePrimaryDepartmentToTheDepartments()
    {
        var a = New();

        a.SetPrimaryDepartment(7);

        a.PrimaryDepartmentId.ShouldBe(7);
        a.AssignmentDepartments.ShouldContain(u => u.DepartmentId == 7);
    }

    [Fact]
    public void SetPrimaryDepartment_DoesNotDuplicateAnAlreadyLinkedDepartment()
    {
        var a = New();
        a.AddDepartment(7);

        a.SetPrimaryDepartment(7);

        a.AssignmentDepartments.Count(u => u.DepartmentId == 7).ShouldBe(1);
    }

    [Fact]
    public void AddDepartment_IsIdempotent()
    {
        var a = New();

        a.AddDepartment(3);
        a.AddDepartment(3);

        a.AssignmentDepartments.Count(u => u.DepartmentId == 3).ShouldBe(1);
    }

    [Fact]
    public void Share_AddsCoOwningDepartments_WithoutChangingThePrimaryOrNumber()
    {
        var a = New();
        a.SetPrimaryDepartment(5);
        a.AssignCode("5 26 005");

        a.Share(8, "Eight");
        a.Share(8, "Eight");
        a.Share(5, "Five");

        a.PrimaryDepartmentId.ShouldBe(5);
        a.Code.ShouldBe("5 26 005");
        a.AssignmentDepartments.Select(u => u.DepartmentId).OrderBy(x => x).ShouldBe([5, 8]);
        a.DomainEvents.OfType<AssignmentShared>().Count().ShouldBe(1);
    }

    [Fact]
    public void Unshare_RemovesCoOwner_ButRefusesThePrimary()
    {
        var a = New();
        a.SetPrimaryDepartment(5);
        a.AddDepartment(8);

        a.Unshare(8, "Eight");

        a.AssignmentDepartments.Select(u => u.DepartmentId).ShouldBe([5]);
        a.DomainEvents.OfType<AssignmentUnshared>().Count().ShouldBe(1);

        Should.Throw<Relay.Core.Features.Assignments.Exceptions.CannotUnsharePrimaryDepartmentException>(
            () => a.Unshare(5, "Five"));
    }
}
