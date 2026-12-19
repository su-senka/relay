using Relay.Core.Common.Messaging;
using Relay.Core.Features.Departments.Contracts;

namespace Relay.Core.Features.Departments.Queries.GetDepartmentByCode;

public record GetDepartmentByCodeQuery(int DepartmentCode) : IRequest<DepartmentResponse>;
