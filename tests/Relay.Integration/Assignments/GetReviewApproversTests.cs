using Microsoft.EntityFrameworkCore;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

public sealed class GetReviewApproversTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Projects_ResponsibleGuid()
    {
        var creator = Guid.NewGuid();
        var responsible = Guid.NewGuid();
        int defaultedId, explicitId;

        await using (var ctx = CreateContext())
        {
            var department = new Department { Code = 5, DepartmentName = "U", Abbreviation = "U" };
            ctx.Departments.Add(department);
            ctx.People.Add(new Person { GUID = creator });
            ctx.People.Add(new Person { GUID = responsible });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

            var defaulted = NewRoot(creator, "/1/", "5 25 001", department.Id);
            ctx.Assignments.Add(defaulted);

            var withResponsible = NewRoot(creator, "/2/", "5 25 002", department.Id);
            withResponsible.AssignResponsible(responsible);
            ctx.Assignments.Add(withResponsible);

            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            defaultedId = defaulted.Id;
            explicitId = withResponsible.Id;
        }

        await using (var ctx = CreateContext())
        {
            var repo = new AssignmentRepository(ctx);
            (await repo.GetReviewApproversAsync(defaultedId))!.ResponsibleGuid.ShouldBe(creator);
            (await repo.GetReviewApproversAsync(explicitId))!.ResponsibleGuid.ShouldBe(responsible);
        }
    }

    [Fact]
    public async Task ReturnsNull_WhenAssignmentDoesNotExist()
    {
        await using var ctx = CreateContext();

        (await new AssignmentRepository(ctx).GetReviewApproversAsync(999_999)).ShouldBeNull();
    }

    private static Assignment NewRoot(Guid createdBy, string hierarchyPath, string code, int primaryDepartmentId)
    {
        var assignment = Assignment.Create(
            createdByGuid: createdBy,
            name: "Test assignment",
            description: string.Empty,
            year: 2025,
            level: 1,
            parentId: null,
            categoryId: null,
            dateStarted: new DateTime(2025, 1, 1),
            dateOfExpectedCompletion: new DateTime(2025, 12, 31),
            percentFinished: 0,
            dateCreated: new DateTime(2025, 1, 1),
            priority: Priority.Normal);
        assignment.AssignHierarchyPath(HierarchyId.Parse(hierarchyPath));
        assignment.AssignCode(code);
        assignment.SetPrimaryDepartment(primaryDepartmentId);
        return assignment;
    }
}
