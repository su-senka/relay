using Relay.Core.Domain.Enums;

namespace Relay.Core.Features.Auditing;

public sealed class AssignmentSnapshot
{
    public DateTime AsOfUtc { get; init; }
    public int AssignmentId { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public State State { get; init; }
    public int PercentFinished { get; init; }
    public DateTime DateStarted { get; init; }
    public DateTime DateOfExpectedCompletion { get; init; }
    public int? CategoryId { get; init; }
    public Guid ResponsibleGuid { get; init; }
    public Guid? LastModifiedByGuid { get; init; }
    public Dictionary<Relationship, List<Guid>> PeopleByRelationship { get; init; } = [];
}
