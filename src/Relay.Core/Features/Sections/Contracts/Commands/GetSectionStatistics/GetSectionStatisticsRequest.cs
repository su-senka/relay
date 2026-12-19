namespace Relay.Core.Features.Sections.Contracts.Commands.GetSectionStatistics;

public class GetSectionStatisticsRequest
{
    public int Year { get; set; }
    public int DepartmentId { get; set; }
    public List<int> SectionIds { get; set; } = [];
    public bool ReturnAllSections { get; set; }
}
