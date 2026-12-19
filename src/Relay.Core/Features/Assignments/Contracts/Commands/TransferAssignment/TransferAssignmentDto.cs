using System.Text.Json.Serialization;

namespace Relay.Core.Features.Assignments.Contracts.Commands.TransferAssignment;

public class TransferAssignmentDto
{
    [JsonPropertyName("assTransferData")]
    public IEnumerable<AssignmentTransferItem> AssignmentsTransferDataBo { get; set; } = [];

    /// <summary>Ignored: the API overwrites it with the caller (SEC-08).</summary>
    [JsonPropertyName("authorGuid")]
    public Guid AuthorGuid { get; set; }
}

public class AssignmentTransferItem
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("childrenToTransfer")]
    public AssignmentTransferItem[] ChildrenToTransfer { get; set; } = [];
}
