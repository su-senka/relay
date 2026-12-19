using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Assignments.Queries.GetNextFreeNumber;

public record GetNextFreeNumberQuery(int Year, int DepartmentId) : IRequest<int>;
