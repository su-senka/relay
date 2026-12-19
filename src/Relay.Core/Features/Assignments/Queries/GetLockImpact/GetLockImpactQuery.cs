using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Queries.GetLockImpact;

namespace Relay.Core.Features.Assignments.Queries.GetLockImpact;

public record GetLockImpactQuery(int Id) : IRequest<GetLockImpactResponse>;
