using Relay.Core.Common.Messaging;
using Relay.Core.Features.Departments.Contracts;

namespace Relay.Core.Features.Departments.Queries.SearchDepartments;

public record SearchDepartmentsQuery(string Value, int AutoCompleteAmount, string UserGuid, bool IsSuperAdmin) : IRequest<IReadOnlyList<DepartmentResponse>>
{
    /// <summary>The <see cref="Value"/> that matches every department.</summary>
    public const string All = "_";
}
