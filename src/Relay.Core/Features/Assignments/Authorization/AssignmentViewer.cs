namespace Relay.Core.Features.Assignments.Authorization;

public sealed record AssignmentViewer(Guid UserGuid, bool HasDepartmentScope);
