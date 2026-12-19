using Shouldly;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Auditing;

namespace Relay.Unit.Auditing;

public sealed class AuditFieldKeysTests
{
    [Theory]
    [InlineData(Relationship.Coworker, "Coworking")]
    [InlineData(Relationship.Solver, "Solver")]
    [InlineData(Relationship.Informed, "Informed")]
    public void ForRelationship_KeepsStablePersistedKeys(Relationship relationship, string expected)
        => AuditFieldKeys.ForRelationship(relationship).ShouldBe(expected);
}
