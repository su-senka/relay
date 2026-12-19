namespace Relay.Core.Features.Assignments.Contracts.Queries.GetHierarchy
{
    public class GetAssignmentHierarchyResponse
    {
        public int Id { get; set; }
        public int RootId { get; set; }
        public int? ParentId { get; set; }
        public int Level { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int PercentFinished { get; set; }
        public List<GetAssignmentHierarchyPersonResponse> SolverList { get; set; } = [];
        public GetAssignmentHierarchyStateResponse State { get; set; }
        public bool CanEdit { get; set; }
        public string CanEditTooltip { get; set; } = string.Empty;
        public bool HasChildren { get; set; }
    }

    public enum GetAssignmentHierarchyStateResponse
    {
        Ongoing,
        Completed,
        Canceled
    }

    public class GetAssignmentHierarchyPersonResponse
    {
        public string DisplayName { get; set; } = string.Empty;
        public string GUID { get; set; } = string.Empty;
    }
}
