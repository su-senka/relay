using Relay.Core.Domain.Entities;
using Relay.Core.Features.Sections.Models;

namespace Relay.Core.Features.Sections.Mapping;

public interface ISectionsMapper
{
    SectionBo MapSectionToSectionBo(Section section);
    SectionBo MapSectionToSectionBoIncludeStats(Section section);
}
