using System.Text.Json.Serialization;
using Relay.Core.Features.Sections.Models;

namespace Relay.Core.Features.Assignments.Models;

public class SectionStatistics
{
    [JsonPropertyName("sections")]
    public IEnumerable<SectionBo> Sections { get; set; } = [];

    [JsonPropertyName("lateAssignments")]
    public IEnumerable<AssignmentDetail> LateAssignments { get; set; } = [];

    public int TotalCount { get; set; }
    public int PageNumber { get; set; }
}
