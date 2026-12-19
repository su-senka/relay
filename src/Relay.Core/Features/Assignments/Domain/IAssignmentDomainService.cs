using Microsoft.EntityFrameworkCore;
using Relay.Core.Domain.Entities;

namespace Relay.Core.Features.Assignments.Domain;

public interface IAssignmentDomainService
{
    Task BuildHierarchyPathAsync(Assignment assignment, int? parentId);
    Task GenerateCodeAsync(Assignment assignment, int primaryDepartmentId, string? reservedNumberGuid = null, string? customCode = null);
    Task RecomputeAncestorProgressAsync(HierarchyId hierarchyPath);
}
