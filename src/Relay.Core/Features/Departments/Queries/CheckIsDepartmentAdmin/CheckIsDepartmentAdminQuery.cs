using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Departments.Queries.CheckIsDepartmentAdmin;

public record CheckIsDepartmentAdminQuery(string Guid, int DepartmentId, bool IsSuperAdmin) : IRequest<bool>;
