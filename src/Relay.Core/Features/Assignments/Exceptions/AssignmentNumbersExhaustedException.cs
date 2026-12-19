namespace Relay.Core.Features.Assignments.Exceptions;

/// <summary>
/// Every number 1–999 of a department's year is taken by a live assignment or a reservation. It used to be
/// a bare Exception and so a 500.
/// </summary>
public sealed class AssignmentNumbersExhaustedException(int departmentCode, int year)
    : Exception($"Department {departmentCode} has no free assignment number left in {year} (1-999).")
{
    public int DepartmentCode { get; } = departmentCode;
    public int Year { get; } = year;
}
