using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Assignments.Queries.CheckPrimaryNumberTaken;

public record CheckPrimaryNumberTakenQuery(short Number, int DepartmentId, int Year) : IRequest<bool>;
