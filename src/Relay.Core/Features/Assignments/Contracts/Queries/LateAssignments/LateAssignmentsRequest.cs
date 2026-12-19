namespace Relay.Core.Features.Assignments.Contracts.Queries.LateAssignments
{
    public class LateAssignmentsRequest
    {
        public int Year { get; set; }

        public int DepartmentId { get; set; }

        public int SectionId { get; set; } = 0;

        public int PageNumber { get; set; } = 1;

        public int PageSize { get; set; } = 10;

        public bool Export { get; set; } = false;
    }
}
