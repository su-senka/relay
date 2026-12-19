using Relay.Core.Common.Messaging;
using Relay.Core.Features.Departments.Contracts;

namespace Relay.Core.Features.Departments.Queries.GetUsersDepartment;

public record GetUsersDepartmentQuery(string UserGuid) : IRequest<DepartmentResponse?>;
