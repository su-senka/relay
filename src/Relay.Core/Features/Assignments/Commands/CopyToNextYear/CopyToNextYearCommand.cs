using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Commands.TransferAssignment;

namespace Relay.Core.Features.Assignments.Commands.CopyToNextYear;

public record CopyToNextYearCommand(TransferAssignmentDto Data, bool Force = false) : IRequest<TransferResult>;
