using Relay.Core.Common.Messaging;
using Relay.Core.Features.Departments.Contracts;

namespace Relay.Core.Features.Departments.Queries.GetDepartmentById;

public record GetDepartmentByIdQuery(int Id) : IRequest<DepartmentResponse>;
