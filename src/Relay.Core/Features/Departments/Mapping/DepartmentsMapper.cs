using Relay.Core.Features.Departments.Models;
using Relay.Core.Features.Departments.Contracts;

namespace Relay.Core.Features.Departments.Mapping;

public class DepartmentsMapper : IDepartmentsMapper
{
    public DepartmentResponse Map(DepartmentDto dto)
    {
        return new DepartmentResponse
        {
            Id = dto.Id,
            Code = dto.Code,
            DepartmentName = dto.DepartmentName,
            Abbreviation = dto.Abbreviation,
            Admins = dto.Admins.Select(a => new DepartmentPersonResponse
            {
                DisplayName = a.DisplayName,
                GUID = a.Guid,
                Username = a.Username,
                Email = a.Email
            }).ToList(),
            Config = new DepartmentConfigResponse
            {
                Id = dto.Config.Id,
                AuthorizeAssignment = dto.Config.AuthorizeAssignment
            }
        };
    }
}
