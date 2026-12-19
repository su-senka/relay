using Relay.Core.Domain.Entities;
using Relay.Core.Features.Sections.Models;

namespace Relay.Core.Features.Sections.Mapping;

public class SectionsMapper : ISectionsMapper
{
    public SectionBo MapSectionToSectionBo(Section section) => new() { Name = section.Name, Id = section.Id };

    public SectionBo MapSectionToSectionBoIncludeStats(Section section)
    {
        var sectionBo = new SectionBo
        {
            Name = section.Name,
            Id = section.Id,
            TotalAssignments = section.TotalAssignments,
            TotalCompletedCount = section.TotalCompletedAssignments,
            TotalLateCount = section.TotalLateAssignments
        };

        return sectionBo;
    }
}
