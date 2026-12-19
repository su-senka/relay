using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Reservations.Commands.RemoveReservedNumber;

public record RemoveReservedNumberCommand(Guid Guid) : IRequest;
