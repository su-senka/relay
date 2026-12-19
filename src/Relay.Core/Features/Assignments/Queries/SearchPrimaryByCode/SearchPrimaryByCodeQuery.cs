using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Models;

namespace Relay.Core.Features.Assignments.Queries.SearchPrimaryByCode;

public record SearchPrimaryByCodeQuery(string SearchString, int Amount) : IRequest<IEnumerable<AssignmentBaseData>>;
