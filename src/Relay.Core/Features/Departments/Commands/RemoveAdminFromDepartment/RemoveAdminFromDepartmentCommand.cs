using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Departments.Commands.RemoveAdminFromDepartment;

public record RemoveAdminFromDepartmentCommand(int DepartmentId, string AdminGuid) : IRequest<Nothing>;
