using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Models;

namespace Relay.Core.Features.Assignments.Queries.GetAssignmentBase;

public record GetAssignmentBaseQuery(int Id, string UserId) : IRequest<AssignmentBaseData>;
