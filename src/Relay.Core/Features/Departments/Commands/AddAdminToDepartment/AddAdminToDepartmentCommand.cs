using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Departments.Commands.AddAdminToDepartment;

public record AddAdminToDepartmentCommand(string PersonGuid, int DepartmentId) : IRequest<Nothing>;
