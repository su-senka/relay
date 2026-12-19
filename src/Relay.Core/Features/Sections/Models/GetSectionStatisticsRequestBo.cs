namespace Relay.Core.Features.Sections.Models;

public class GetSectionStatisticsRequestBo
{
    public int Year { get; set; }
    public int DepartmentId { get; set; }
    public List<int> SectionIds { get; set; } = [];
    public bool ReturnAllSections = false;
}
