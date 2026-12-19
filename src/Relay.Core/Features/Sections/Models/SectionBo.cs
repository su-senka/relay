using System.Text.Json.Serialization;

namespace Relay.Core.Features.Sections.Models;

public class SectionBo
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("milName")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("totalAss")]
    public int TotalAssignments { get; set; }

    [JsonPropertyName("totalCompleted")]
    public int TotalCompletedCount { get; set; }

    [JsonPropertyName("totalLate")]
    public int TotalLateCount { get; set; }

    public override bool Equals(object? obj)
    {
        if (obj == null)
            return false;

        var section = (SectionBo)obj;
        var isEqual = Id == section.Id;

        return isEqual;
    }

    public override int GetHashCode()
    {
        return Id.GetHashCode();
    }
}
