using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;

namespace Relay.Core.Features.Assignments.Models;

public sealed class AssignmentHierarchyNode
{
    public int Id { get; set; }
    public int RootId { get; set; }
    public Guid ResponsibleGuid { get; set; }
    public int? ParentId { get; set; }
    public int Level { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int PercentFinished { get; set; }
    public DateTime DateStarted { get; set; }
    public DateTime DateOfExpectedCompletion { get; set; }
    public State State { get; set; }
    public bool HasChildren { get; set; }
    public State? ParentState { get; set; }
    public List<AssignmentPerson> AssignmentPeople { get; set; } = [];
}
