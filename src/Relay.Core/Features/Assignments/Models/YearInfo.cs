using System.Text.Json.Serialization;

namespace Relay.Core.Features.Assignments.Models;

public class YearInfo
{
    [JsonPropertyName("year")]
    public int Year { get; set; }

    [JsonPropertyName("totalPrimary")]
    public int TotalPrimary { get; set; }

    [JsonPropertyName("totalSecondary")]
    public int TotalSecondary { get; set; }

    [JsonPropertyName("totalUnclosed")]
    public int TotalUnclosed { get; set; }
}
