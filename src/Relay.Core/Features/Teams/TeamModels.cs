namespace Relay.Core.Features.Teams;

// "Teams": what the repository reads.

/// <summary>A team as lists show it, with its department and how many members it has.</summary>
public sealed record TeamSummary(
    int Id, int DepartmentId, int DepartmentCode, string DepartmentAbbreviation, string Name, string? Description, int MemberCount);

/// <summary>A member's open tasks (Solver or Coworker) in the team's department and year.</summary>
public sealed record MemberWork(Guid PersonGuid, int Open, int Overdue);
