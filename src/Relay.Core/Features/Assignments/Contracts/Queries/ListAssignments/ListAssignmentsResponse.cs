using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments
{
    public record ListAssignmentsResponse(
        List<ListAssignmentsAssignmentResponse> Results,
        int Count);


    public enum ListAssignmentsStateResponse
    {
        [Display(Name = "Ongoing")]
        Ongoing,
        [Display(Name = "Completed")]
        Completed,
        [Display(Name = "Canceled")]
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
