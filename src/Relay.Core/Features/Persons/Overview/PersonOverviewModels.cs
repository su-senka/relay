using System.Text.Json.Serialization;
using Relay.Core.Domain.Enums;

namespace Relay.Core.Features.Persons.Overview;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PersonRole
{
    Created,
    Responsible,
    Solver,
    Coworker,
    Informed
}

[JsonConverter(typeof(JsonStringEnumConverter))]
/// <summary>The person page's segments: the app's disjoint states, then all of them.</summary>
public enum PersonWorkStatus
{
    Ongoing,
    InReview,
    Overdue,
    // Completed and Canceled apart, not one filter for both.
    Completed,
    Canceled,
    All
}

public sealed record PersonAssignmentRow(
    int Id,
    string Code,
    string Name,
    State State,
    DateTime DateStarted,
    DateTime DateOfExpectedCompletion,
    DateTime? DateClosed,
    int PercentFinished,
    bool IsLocked,
    IReadOnlyList<PersonRole> Roles,
    bool CanceledByAncestor = false);

public sealed record PersonAssignmentPage(
    IReadOnlyList<PersonAssignmentRow> Items,
    int TotalCount,
    IReadOnlyDictionary<PersonRole, int> RoleCounts);

public sealed record PersonHeader(Guid Guid, string Name, string Mail, int? DepartmentId, string? DepartmentCode, string? DepartmentName);

public sealed record PersonOverview(
    PersonHeader Person,
    int Months,
    PersonWorkStats Stats,
    int GivenOutOngoing,
    DepartmentComparison? Comparison);

public sealed record DepartmentPersonLoad(Guid Guid, string Name, int Ongoing, int Overdue, int DueSoon);
