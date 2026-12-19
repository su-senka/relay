using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Positions.Commands.UpdatePosition;

public record UpdatePositionCommand(int Id, string Abbreviation, string PositionName, string ManagerGuid) : IRequest<Nothing>;
