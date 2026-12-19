using Relay.Core.Features.Departments.Models;
using Relay.Core.Features.Departments.Contracts;

namespace Relay.Core.Features.Departments.Mapping;

public interface IDepartmentsMapper
{
    DepartmentResponse Map(DepartmentDto dto);
}
