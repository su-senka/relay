using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Queries.GetCompletionTrend;

namespace Relay.Core.Features.Assignments.Queries.GetCompletionTrend;

public record GetCompletionTrendQuery(int DepartmentId, int Year) : IRequest<GetCompletionTrendResponse>;
