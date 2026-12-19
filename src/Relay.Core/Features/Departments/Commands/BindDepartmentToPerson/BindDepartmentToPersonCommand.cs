using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Departments.Commands.BindDepartmentToPerson;

public record BindDepartmentToPersonCommand(string PersonGuid, int DepartmentId) : IRequest<Nothing>;
