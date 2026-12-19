using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Models;

namespace Relay.Core.Features.Assignments.Queries.GetActiveYearsInfo;

public record GetActiveYearsInfoQuery(int DepartmentId) : IRequest<IEnumerable<YearInfo>>;
