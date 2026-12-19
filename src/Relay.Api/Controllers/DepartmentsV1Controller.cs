using Asp.Versioning;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using static Relay.Api.ServiceCollectionExtensions;

using Relay.Core.Extensions;
using Relay.Core.Features.Departments.Commands.AddAdminToDepartment;
using Relay.Core.Features.Departments.Queries.ListDepartmentMembers;
using Relay.Core.Features.Departments.Commands.CreateDepartment;
using Relay.Core.Features.Departments.Commands.RemoveAdminFromDepartment;
using Relay.Core.Features.Departments.Commands.UpdateDepartment;
using Relay.Core.Features.Departments.Queries.CheckIsAnyDepartmentAdmin;
using Relay.Core.Features.Departments.Queries.CheckIsDepartmentAdmin;
using Relay.Core.Features.Departments.Queries.GetAllDepartmentIds;
using Relay.Core.Features.Departments.Queries.GetDepartmentByCode;
using Relay.Core.Features.Departments.Queries.GetDepartmentById;
using Relay.Core.Features.Departments.Queries.GetUsersDepartment;
using Relay.Core.Features.Departments.Queries.SearchDepartments;
using Relay.Core.Features.Departments.Contracts.Commands.AddAdminToDepartment;
using Relay.Core.Features.Departments.Contracts.Commands.CreateDepartment;
using Relay.Core.Features.Departments.Contracts.Queries.CheckIsAnyDepartmentAdmin;
using Relay.Core.Features.Departments.Contracts.Queries.CheckIsDepartmentAdmin;
using Relay.Core.Features.Departments.Contracts.Queries.GetAllDepartmentIds;
using Relay.Core.Features.Departments.Contracts.Queries.GetDepartmentByCode;
using Relay.Core.Features.Departments.Contracts.Queries.GetDepartmentById;
using Relay.Core.Features.Departments.Contracts.Queries.GetUsersDepartment;
using Relay.Core.Features.Departments.Contracts.Queries.SearchDepartments;

namespace Relay.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/departments")]
[Authorize]
public class DepartmentsV1Controller(IMediator mediator) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(CreateDepartmentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<CreateDepartmentResponse>> Create([FromBody] CreateDepartmentRequest request, CancellationToken cancellationToken)
    {
        var id = await mediator.Send(new CreateDepartmentCommand(request.Code, request.DepartmentName, request.Abbreviation), cancellationToken);
        return Created(string.Empty, new CreateDepartmentResponse { Id = id });
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateDepartmentRequest request, CancellationToken cancellationToken)
    {
        await mediator.Send(new UpdateDepartmentCommand(id, request.DepartmentName, request.Abbreviation, request.AdminGuids ?? []), cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(GetDepartmentByIdResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GetDepartmentByIdResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var department = await mediator.Send(new GetDepartmentByIdQuery(id), cancellationToken);
        return Ok(new GetDepartmentByIdResponse { Department = department });
    }

    [HttpGet("code/{departmentCode:int}")]
    [ProducesResponseType(typeof(GetDepartmentByCodeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GetDepartmentByCodeResponse>> GetByCode(int departmentCode, CancellationToken cancellationToken)
    {
        var department = await mediator.Send(new GetDepartmentByCodeQuery(departmentCode), cancellationToken);
        return Ok(new GetDepartmentByCodeResponse { Department = department });
    }

    [HttpGet("ids")]
    [ProducesResponseType(typeof(GetAllDepartmentIdsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<GetAllDepartmentIdsResponse>> GetAllIds([FromQuery] string filter, CancellationToken cancellationToken)
    {
        var ids = await mediator.Send(new GetAllDepartmentIdsQuery(filter), cancellationToken);
        return Ok(new GetAllDepartmentIdsResponse { DepartmentIds = ids });
    }

    [HttpGet("users/{userGuid}/department")]
    [ProducesResponseType(typeof(GetUsersDepartmentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<GetUsersDepartmentResponse>> GetUsersDepartment(string userGuid, CancellationToken cancellationToken)
    {
        var department = await mediator.Send(new GetUsersDepartmentQuery(userGuid), cancellationToken);
        return Ok(new GetUsersDepartmentResponse { Department = department });
    }

    /// <summary>
    /// Every department the caller may pick (all of them for a super admin, the ones they administer
    /// otherwise). The app loads it once per page, so it stays outside the typed-search limit.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(SearchDepartmentsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SearchDepartmentsResponse>> List(CancellationToken cancellationToken)
    {
        var departments = await mediator.Send(
            new SearchDepartmentsQuery(SearchDepartmentsQuery.All, int.MaxValue, User.GetGuid(), User.IsSuperAdmin()),
            cancellationToken);

        return Ok(new SearchDepartmentsResponse { Departments = departments });
    }

    [HttpGet("search")]
    [EnableRateLimiting(SearchRateLimitPolicy)]
    [ProducesResponseType(typeof(SearchDepartmentsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<SearchDepartmentsResponse>> SearchDepartments([FromQuery] string value, [FromQuery] int autoCompleteAmount, CancellationToken cancellationToken)
    {
        var departments = await mediator.Send(
            new SearchDepartmentsQuery(value, autoCompleteAmount, User.GetGuid(), User.IsSuperAdmin()),
            cancellationToken);

        return Ok(new SearchDepartmentsResponse { Departments = departments });
    }

    /// <summary>The department's people, admins marked. For its admins and super admins.</summary>
    [HttpGet("{departmentId:int}/members")]
    [ProducesResponseType(typeof(IReadOnlyList<DepartmentMemberResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<DepartmentMemberResponse>>> GetMembers(int departmentId, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new ListDepartmentMembersQuery(departmentId), cancellationToken));

    [HttpPost("{departmentId:int}/admins")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> AddAdminToDepartment(int departmentId, [FromBody] AddAdminToDepartmentRequest request, CancellationToken cancellationToken)
    {
        await mediator.Send(new AddAdminToDepartmentCommand(request.PersonGuid, departmentId), cancellationToken);
        return Ok();
    }

    [HttpDelete("{departmentId:int}/admins/{adminGuid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveDepartmentAdmin(int departmentId, string adminGuid, CancellationToken cancellationToken)
    {
        await mediator.Send(new RemoveAdminFromDepartmentCommand(departmentId, adminGuid), cancellationToken);
        return NoContent();
    }

    [HttpGet("{departmentId:int}/admins/{guid}")]
    [ProducesResponseType(typeof(CheckIsDepartmentAdminResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<CheckIsDepartmentAdminResponse>> IsAdmin(string guid, int departmentId, CancellationToken cancellationToken)
    {
        var isDepartmentAdmin = await mediator.Send(new CheckIsDepartmentAdminQuery(guid, departmentId, User.IsSuperAdmin()), cancellationToken);
        return Ok(new CheckIsDepartmentAdminResponse { IsDepartmentAdmin = isDepartmentAdmin });
    }

    [HttpGet("admins/{guid}")]
    [ProducesResponseType(typeof(CheckIsAnyDepartmentAdminResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<CheckIsAnyDepartmentAdminResponse>> IsAnyDepartmentAdmin(string guid, CancellationToken cancellationToken)
    {
        var isAnyDepartmentAdmin = await mediator.Send(new CheckIsAnyDepartmentAdminQuery(guid, User.IsSuperAdmin()), cancellationToken);
        return Ok(new CheckIsAnyDepartmentAdminResponse { IsAnyDepartmentAdmin = isAnyDepartmentAdmin });
    }
}
