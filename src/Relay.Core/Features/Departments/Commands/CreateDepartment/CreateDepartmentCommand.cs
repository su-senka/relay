using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Departments.Commands.CreateDepartment;

public record CreateDepartmentCommand(int Code, string DepartmentName, string Abbreviation) : IRequest<int>;
