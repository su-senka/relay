using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Models;

namespace Relay.Core.Features.Assignments.Queries.GetPrimaryByYear;

public record GetPrimaryByYearQuery(int Year, int DepartmentId) : IRequest<IEnumerable<AssignmentBaseData>>;
