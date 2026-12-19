using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Departments.Queries.GetAllDepartmentIds;

public record GetAllDepartmentIdsQuery(string Filter) : IRequest<IReadOnlyList<int>>;
