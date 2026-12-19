using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Positions.Commands.AddPosition;

public record AddPositionCommand(string Abbreviation, string PositionName, string ManagerGuid, int DepartmentId) : IRequest<Nothing>;
