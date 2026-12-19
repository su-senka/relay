using Relay.Core.Domain.Enums;

namespace Relay.Core.Domain.Entities;

public class AssignmentPerson
{
    public AssignmentPerson()
    {
    }

    public AssignmentPerson(int assignmentId, Guid personGUID, Relationship relation)
    {
        AssignmentId = assignmentId;
        PersonGuid = personGUID;
        Relationship = relation;
    }

    public int Id { get; set; }
    public int AssignmentId { get; set; }
    public Assignment Assignment { get; set; } = null!;
    public Guid PersonGuid { get; set; }
    public Person Person { get; set; } = null!;

    public Relationship Relationship { get; set; }
}
