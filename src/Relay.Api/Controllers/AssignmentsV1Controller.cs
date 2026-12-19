using Asp.Versioning;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using static Relay.Api.ServiceCollectionExtensions;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Commands.CopyToNextYear;
using Relay.Core.Features.Assignments.Commands.CreateAssignment;
using Relay.Core.Features.Assignments.Commands.DeleteAssignment;
using Relay.Core.Features.Assignments.Commands.EditAssignment;
using Relay.Core.Features.Assignments.Commands.PinAssignment;
using Relay.Core.Features.Assignments.Commands.ChangeAssignmentSharing;
using Relay.Core.Features.Assignments.Commands.ReviewAssignment;
using Relay.Core.Features.Assignments.Commands.UnpinAssignment;
using Relay.Core.Features.Assignments.Contracts.Commands.ChangeAssignmentSharing;
using Relay.Core.Features.Assignments.Contracts.Commands.ReviewAssignment;
using Relay.Core.Domain.Enums;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Contracts.Commands.TransferAssignment;
using Relay.Core.Features.Assignments.Contracts.Queries.AuthorizeAssignmentEdit;
using Relay.Core.Features.Assignments.Queries.AnySubordinates;
using Relay.Core.Features.Assignments.Queries.AnyUnclosedSubordinates;
using Relay.Core.Features.Assignments.Queries.CheckPrimaryNumberTaken;
using Relay.Core.Features.Assignments.Queries.CountPrimaryByYear;
using Relay.Core.Features.Assignments.Queries.CountSubordinates;
using Relay.Core.Features.Assignments.Queries.ExportLateAssignments;
using Relay.Core.Features.Assignments.Queries.GetActiveYearsInfo;
using Relay.Core.Features.Assignments.Queries.GetAssignmentBase;
using Relay.Core.Features.Assignments.Queries.GetAssignmentById;
using Relay.Core.Features.Assignments.Queries.GetAssignmentDetail;
using Relay.Core.Features.Assignments.Queries.GetAssignmentHierarchy;
using Relay.Core.Features.Assignments.Queries.GetAssignmentHierarchyChildren;
using Relay.Core.Features.Assignments.Queries.GetLateAssignments;
using Relay.Core.Features.Assignments.Queries.GetCompletionTrend;
using Relay.Core.Features.Assignments.Contracts.Queries.GetCompletionTrend;
using Relay.Core.Features.Assignments.Queries.GetNextFreeNumber;
using Relay.Core.Features.Assignments.Queries.GetPersonalAssignmentsCounts;
using Relay.Core.Features.Assignments.Queries.GetPinnedAssignments;
using Relay.Core.Features.Assignments.Queries.GetPrimaryByYear;
using Relay.Core.Features.Assignments.Queries.GetSharedAssignmentIds;
using Relay.Core.Features.Assignments.Queries.GetSubordinates;
using Relay.Core.Features.Assignments.Queries.ListAssignments;
using Relay.Core.Features.Assignments.Queries.ListPersonalAssignments;
using Relay.Core.Features.Assignments.Queries.SearchPrimaryByCode;
using Relay.Core.Features.Departments.Queries.CheckIsAnyDepartmentAdmin;
using Relay.Core.Features.Assignments;
using Relay.Core.Features.Assignments.Contracts.Commands.CreateAssignment;
using Relay.Core.Features.Assignments.Contracts.Commands.EditAssignment;
using Relay.Core.Features.Assignments.Contracts.Commands.PinAssignment;
using Relay.Core.Features.Assignments.Contracts.Queries.GetAssignmentById;
using Relay.Core.Features.Assignments.Contracts.Queries.LateAssignments;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;
using Relay.Core.Features.Assignments.Contracts.Queries.ListPersonalAssignments;
using Relay.Core.Features.Assignments.Contracts.Queries.GetPersonalAssignments;

namespace Relay.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/assignments")]
[Authorize]
public class AssignmentsV1Controller(IMediator mediator, IAssignmentAuthorizationService assignmentAuthorizationService) : ControllerBase
{
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(GetAssignmentByIdResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetAssignmentByIdResponse>> GetAssignmentById(
        int id,
        CancellationToken cancellationToken)
    {
        var query = new GetAssignmentByIdQuery(id);
        var assignment = await mediator.Send(query, cancellationToken);

        var response = new GetAssignmentByIdResponse
        {
            Assignment = assignment
        };

        return Ok(response);
    }

    [HttpPost]
    [ProducesResponseType(typeof(CreateAssignmentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CreateAssignmentResponse>> CreateAssignment(
        [FromBody] CreateAssignmentRequest request,
        CancellationToken cancellationToken)
    {
        var isAdmin = await mediator.Send(new CheckIsAnyDepartmentAdminQuery(User.GetGuid(), User.IsSuperAdmin()), cancellationToken);
        var command = new CreateAssignmentCommand(
            request,
            User.GetGuid(),
            isAdmin,
            TaskCreationPolicyOptions.AllowBackdatedTaskDays);
        var response = await mediator.Send(command, cancellationToken);

        return CreatedAtAction(nameof(GetAssignmentById), new { id = response.Id }, response);
    }

    [HttpPut]
    [ProducesResponseType(typeof(EditAssignmentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<EditAssignmentResponse>> UpdateAssignment(
        [FromBody] EditAssignmentRequest request,
        CancellationToken cancellationToken)
    {
        var command = new EditAssignmentCommand(request, User.GetGuid());
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("review")]
    [ProducesResponseType(typeof(ReviewAssignmentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReviewAssignmentResponse>> ReviewAssignment(
        [FromBody] ReviewAssignmentRequest request,
        CancellationToken cancellationToken)
    {
        var command = new ReviewAssignmentCommand(request, User.GetGuid());
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("sharing")]
    [ProducesResponseType(typeof(ChangeAssignmentSharingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ChangeAssignmentSharingResponse>> ChangeSharing(
        [FromBody] ChangeAssignmentSharingRequest request,
        CancellationToken cancellationToken)
    {
        var command = new ChangeAssignmentSharingCommand(request, User.GetGuid());
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteAssignment(
        int id,
        CancellationToken cancellationToken)
    {
        var command = new DeleteAssignmentCommand(id);
        await mediator.Send(command, cancellationToken);

        return NoContent();
    }

    [HttpGet]
    [HttpPost("list")]
    [ProducesResponseType(typeof(ListAssignmentsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ListAssignmentsResponse>> ListAssignments(
        [FromBody] ListAssignmentsRequest request,
        CancellationToken cancellationToken)
    {
        MarkGetBodyDeprecated("/api/v1/assignments/list");
        var result = await mediator.Send(new ListAssignmentsQuery(request), cancellationToken);
        return Ok(result);
    }

    [HttpGet("search")]
    [EnableRateLimiting(SearchRateLimitPolicy)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> SearchPrimaryByCode(
        [FromQuery] string searchString,
        [FromQuery] int amount,
        CancellationToken cancellationToken = default)
    {
        var assignments = await mediator.Send(new SearchPrimaryByCodeQuery(searchString, amount), cancellationToken);
        return Ok(assignments);
    }

    [HttpGet("sharedids/{departmentId:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetSharedIds(
        int departmentId,
        CancellationToken cancellationToken = default)
    {
        var sharedIds = await mediator.Send(new GetSharedAssignmentIdsQuery(departmentId), cancellationToken);
        return Ok(sharedIds);
    }

    [HttpPost("can-edit")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CanEdit(
        [FromBody] AssignmentAuthDataDto data,
        CancellationToken cancellationToken = default)
    {
        if (User.IsSuperAdmin())
            return Accepted();

        var isPartOf = await assignmentAuthorizationService.AuthorizeAssignmentEdit(data.AssId, data.DepartmentId, new Guid(User.GetGuid()));
        return isPartOf ? Accepted() : Unauthorized();
    }

    [HttpGet("firstunusedprimarynumber/{year:int}/{departmentId:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetFirstUnusedPrimaryNumber(
        int year,
        int departmentId,
        CancellationToken cancellationToken = default)
    {
        var nextFreeNumber = await mediator.Send(new GetNextFreeNumberQuery(year, departmentId), cancellationToken);
        return Ok(nextFreeNumber);
    }

    [HttpGet("primarybase/{year:int}/{departmentId:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetPrimaryAssignmentsBase(
        int year,
        int departmentId,
        CancellationToken cancellationToken = default)
    {
        var assignments = await mediator.Send(new GetPrimaryByYearQuery(year, departmentId), cancellationToken);
        return Ok(assignments.ToArray());
    }

    [HttpGet("hierarchy/{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetAssignmentHierarchy(int id, CancellationToken cancellationToken = default)
    {
        var assignment = await mediator.Send(new GetAssignmentHierarchyQuery(id, User.GetGuid()), cancellationToken);
        return Ok(assignment);
    }

    [HttpGet("hierarchy-children/{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetAssignmentHierarchyChildren(int id, CancellationToken cancellationToken = default)
    {
        var children = await mediator.Send(new GetAssignmentHierarchyChildrenQuery(id, User.GetGuid()), cancellationToken);
        return Ok(children);
    }

    [HttpGet("pinned")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> ListPinnedAssignments(
        CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(new GetPinnedAssignmentsQuery(User.GetGuid()), cancellationToken);
        return Ok(result);
    }

    [HttpPut("pin/{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> PinAssignment(
        int id,
        [FromBody] PinAssignmentRequest request,
        CancellationToken cancellationToken = default)
    {
        _ = request;
        var result = await mediator.Send(new PinAssignmentCommand(id, User.GetGuid()), cancellationToken);

        return result switch
        {
            PinResult.Success => Ok(PinAssignmentResultResponse.Success),
            PinResult.Conflict => Conflict(PinAssignmentResultResponse.Conflict),
            PinResult.MaxedOut => BadRequest(PinAssignmentResultResponse.MaxedOut),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, @"Unknown pin result."),
        };
    }

    [HttpPut("unpin/{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> UnpinAssignment(
        int id,
        [FromBody] PinAssignmentRequest request,
        CancellationToken cancellationToken = default)
    {
        _ = request;
        await mediator.Send(new UnpinAssignmentCommand(id, User.GetGuid()), cancellationToken);
        return Ok();
    }

    [HttpGet("personal")]
    [HttpPost("personal/list")]
    [ProducesResponseType(typeof(ListPersonalAssignmentsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ListPersonalAssignmentsResponse>> ListPersonal(
        [FromBody] ListPersonalAssingmentsRequest filters,
        CancellationToken cancellationToken = default)
    {
        MarkGetBodyDeprecated("/api/v1/assignments/personal/list");
        filters.PersonGuid = Guid.Parse(User.GetGuid());
        var assignments = await mediator.Send(new ListPersonalAssignmentsQuery(filters), cancellationToken);
        return Ok(assignments);
    }

    private void MarkGetBodyDeprecated(string successorPath)
    {
        if (!HttpMethods.IsGet(Request.Method))
            return;

        Response.Headers["Deprecation"] = "true";
        Response.Headers["Link"] = $"<{successorPath}>; rel=\"successor-version\"";
    }

    [HttpGet("personal-counts")]
    [ProducesResponseType(typeof(GetPersonalAssignmentsCountsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetPersonalAssignmentsCountsResponse>> GetPersonalAssignmentsCounts(
        CancellationToken cancellationToken = default)
    {
        var personGuid = Guid.Parse(User.GetGuid());
        var data = await mediator.Send(new GetPersonalAssignmentsCountsQuery(personGuid), cancellationToken);
        return Ok(data);
    }

    [HttpGet("completion-trend")]
    [ProducesResponseType(typeof(GetCompletionTrendResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetCompletionTrendResponse>> GetCompletionTrend(
        [FromQuery] int departmentId,
        [FromQuery] int year,
        CancellationToken cancellationToken = default)
    {
        var data = await mediator.Send(new GetCompletionTrendQuery(departmentId, year), cancellationToken);
        return Ok(data);
    }

    [HttpGet("subordinates/{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetSubordinateAssignments(int id, CancellationToken cancellationToken = default)
    {
        var assignments = await mediator.Send(new GetSubordinatesQuery(id), cancellationToken);
        return Ok(assignments);
    }

    [HttpGet("any-subordinates/{id:int}")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<bool>> AnySubordinateAssignments(
        int id,
        CancellationToken cancellationToken = default)
    {
        var hasSubordinates = await mediator.Send(new AnySubordinatesQuery(id), cancellationToken);
        return Ok(hasSubordinates);
    }

    [HttpGet("anyunclosedsubs/{id:int}")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<bool>> AnyUnclosedSubordinates(
        int id,
        CancellationToken cancellationToken = default)
    {
        var anyUnclosedSubs = await mediator.Send(new AnyUnclosedSubordinatesQuery(id), cancellationToken);
        return Ok(anyUnclosedSubs);
    }

    [HttpGet("isprimarytaken")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<bool>> IsPrimaryNumberTaken(
        [FromQuery] short number,
        [FromQuery] int departmentId,
        [FromQuery] int year,
        CancellationToken cancellationToken = default)
    {
        var isTaken = await mediator.Send(new CheckPrimaryNumberTakenQuery(number, departmentId, year), cancellationToken);
        return Ok(isTaken);
    }

    [HttpGet("countprimary/{year:int}/{departmentId:int}")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<int>> CountPrimaryAssignments(
        int year,
        int departmentId,
        CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(new CountPrimaryByYearQuery(year, departmentId), cancellationToken);
        return Ok(result);
    }

    [HttpGet("countsubordinates/{id:int}")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<int>> CountSubordinates(
        int id,
        CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(new CountSubordinatesQuery(id), cancellationToken);
        return Ok(result);
    }

    [HttpPost("transfer")]
    [ProducesResponseType(typeof(TransferResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> TransferToNextYear(
        [FromBody] TransferAssignmentDto data,
        [FromQuery] bool force = false,
        CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(new CopyToNextYearCommand(data, force), cancellationToken);
        return Ok(result);
    }

    [HttpGet("getbasebyid/{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetAssignmentBaseData(
        int id,
        CancellationToken cancellationToken = default)
    {
        var assignment = await mediator.Send(new GetAssignmentBaseQuery(id, User.GetGuid()), cancellationToken);
        return Ok(assignment);
    }

    [HttpGet("detail/{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetAssignmentDetail(
        int id,
        CancellationToken cancellationToken = default)
    {
        var assignment = await mediator.Send(new GetAssignmentDetailQuery(id), cancellationToken);
        return Ok(assignment);
    }

    [HttpGet("activeyearsinfo/{departmentId:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetActiveYearsInfo(
        int departmentId,
        CancellationToken cancellationToken = default)
    {
        var years = await mediator.Send(new GetActiveYearsInfoQuery(departmentId), cancellationToken);
        return Ok(years);
    }

    [HttpGet("late-assignments")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetLateAssignments(
        [FromQuery] LateAssignmentsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Export)
            return await mediator.Send(new ExportLateAssignmentsQuery(request), cancellationToken);

        var summary = await mediator.Send(new GetLateAssignmentsQuery(request), cancellationToken);
        return Ok(summary);
    }
}
