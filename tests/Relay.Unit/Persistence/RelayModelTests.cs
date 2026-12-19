using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Infra.Persistence.Context;

namespace Relay.Unit.Persistence;

public class RelayModelTests
{
    private static RelayContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<RelayContext>()
            .UseSqlServer(
                "Server=localhost;Database=model-check;Trusted_Connection=True;TrustServerCertificate=True;",
                o => o.UseHierarchyId())
            .Options;
        return new RelayContext(options);
    }

    [Fact]
    public void Model_BuildsWithoutError()
    {
        using var context = CreateContext();

        context.Model.ShouldNotBeNull();
    }

    [Theory]
    [InlineData(nameof(Assignment.AssignmentPeople))]
    [InlineData(nameof(Assignment.AssignmentDepartments))]
    [InlineData(nameof(Assignment.Sections))]
    [InlineData(nameof(Assignment.Tags))]
    public void OwnedCollection_MapsToPrivateBackingField(string navigationName)
    {
        using var context = CreateContext();
        var assignment = context.Model.FindEntityType(typeof(Assignment))!;

        INavigationBase? nav = assignment.FindNavigation(navigationName)
                               ?? (INavigationBase?)assignment.FindSkipNavigation(navigationName);

        nav.ShouldNotBeNull($"{navigationName} should be a mapped navigation");
        nav!.GetFieldName().ShouldStartWith("_", Case.Sensitive,
            $"{navigationName} should read/write through its private backing field");
    }
}
