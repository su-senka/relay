using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments
{
    public record ListAssignmentsResponse(
        List<ListAssignmentsAssignmentResponse> Results,
        int Count);

    public enum ListAssignmentsPriorityResponse
    {
        [Display(Name = "Unspecified")]
        None = 0,
        [Display(Name = "Low")]
        Low = 1,
        [Display(Name = "Normal")]
        Normal = 2,
        [Display(Name = "High")]
        High = 3
    }

    public enum ListAssignmentsStateResponse
    {
        [Display(Name = "Ongoing")]
        Ongoing,
        [Display(Name = "Completed")]
        Completed,
        [Display(Name = "Cancelled")]
        Canceled
    }

    public class ListAssignmentsPersonResponse
    {
        public string DisplayName { get; set; } = string.Empty;

        public string GUID { get; set; } = string.Empty;

        public string Username { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;
    }

    public class ListAssignmentsSectionResponse
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    public class ListAssignmentsDepartmentResponse
    {
        public int Id { get; set; }

        public int Code { get; set; }
    }

    public class ListAssignmentsCategoryResponse
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }
}
