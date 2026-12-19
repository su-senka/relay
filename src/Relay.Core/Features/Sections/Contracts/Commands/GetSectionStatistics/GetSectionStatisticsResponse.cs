namespace Relay.Core.Features.Sections.Contracts.Commands.GetSectionStatistics;

public class GetSectionStatisticsResponse
{
    public List<GetSectionStatisticsSectionResponse> SectionList { get; set; } = [];
}

public class GetSectionStatisticsSectionResponse
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int TotalAssignments { get; set; }

    public int TotalCompletedCount { get; set; }

    public int TotalLateCount { get; set; }

    /// <summary>Canceled: left out of the card's rate.</summary>
    public int TotalCanceledCount { get; set; }
}
