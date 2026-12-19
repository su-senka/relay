using Relay.Core.Domain.Entities;
using Relay.Core.Features.Sections.Models;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface ISectionsRepository
{
    Task<Section> GetByIdAsync(int sectionId);
    Task<IEnumerable<Section>> GetSectionsBySearchStringAsync(string searchString, int departmentId, int autoCompleteMax, CancellationToken token);
    Task<IEnumerable<Section>> GetSectionStatisticsAsync(GetSectionStatisticsFilter filter);
    Task<IEnumerable<Section>> GetDepartmentsSectionsAsync(int departmentId);
    /// <summary>Section id → its department id, for the ids that exist.</summary>
    Task<Dictionary<int, int>> GetDepartmentIdsAsync(IEnumerable<int> sectionIds);
    Task<bool> AnyAssignmentsAsync(int id);
    Task<bool> Async(string name, int departmentId);

    Task AddAsync(Section sectionModel);
    Task UpdateAsync(Section ctr);
    Task DeleteAsync(Section section);

    Task<int> CountDepartmentsAsync(int departmentId);
}
