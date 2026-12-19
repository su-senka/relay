using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Departments.Queries.CheckIsAnyDepartmentAdmin;

public record CheckIsAnyDepartmentAdminQuery(string Guid, bool IsSuperAdmin) : IRequest<bool>;
