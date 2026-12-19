namespace Relay.Core.Features.Assignments.Contracts.Queries.ListPersonalAssignments
{
    public static class ListPersonalAssignmentsAssignmentResponseExtensions
    {
        public static string GetDepartmentsAsString(this ListPersonalAssignmentsAssignmentsResponse assignment, int currentDepartmentId)
        {
            return string.Join("; ", assignment.Departments.Where(x => x.Id != currentDepartmentId).Select(u => u.Code));
        }
    }
}
