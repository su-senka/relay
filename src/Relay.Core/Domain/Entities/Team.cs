namespace Relay.Core.Domain.Entities;

/// <summary>
/// "Team": people who work together, kept by the admins of one department.
/// Members may come from any department. A team grants nothing: no permission or visibility follows
/// from it; it filters lists and adds its members to a task in one step.
/// </summary>
public class Team
{
    public const int NameLength = 100;
    public const int DescriptionLength = 500;

    public int Id { get; set; }

    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    public Guid CreatedByGuid { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public List<TeamMember> Members { get; set; } = [];
}

public class TeamMember
{
    public int TeamId { get; set; }
    public Team Team { get; set; } = null!;

    public Guid PersonGuid { get; set; }
    public Person Person { get; set; } = null!;

    public Guid AddedByGuid { get; set; }
    public DateTime AddedAtUtc { get; set; }
}
