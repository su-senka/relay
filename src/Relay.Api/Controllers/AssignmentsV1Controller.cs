using Asp.Versioning;
using Relay.Core.Common.Messaging;
using Relay.Core.Features.Teams;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using static Relay.Api.ServiceCollectionExtensions;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Commands.CopyToNextYear;
using Relay.Core.Features.Assignments.Commands.CreateAssignment;
using Relay.Core.Features.Assignments.Commands.DeleteAssignment;
using Relay.Core.Features.Assignments.Commands.PinAssignment;
using Relay.Core.Features.Assignments.Commands.ChangeAssignmentLock;
using Relay.Core.Features.Assignments.Commands.ChangeAssignmentSharing;
using Relay.Core.Features.Assignments.Commands.ReviewAssignment;
using Relay.Core.Features.Assignments.Commands.UnpinAssignment;
using Relay.Core.Features.Assignments.Contracts.Commands.ChangeAssignmentLock;
using Relay.Core.Features.Assignments.Contracts.Commands.ChangeAssignmentSharing;
using Relay.Core.Features.Assignments.Contracts.Commands.ReviewAssignment;
using Relay.Core.Domain.Enums;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Contracts.Commands.TransferAssignment;
using Relay.Core.Features.Assignments.Contracts.Queries.AuthorizeAssignmentEdit;
using Relay.Core.Features.Assignments.Queries.AnySubordinates;
using Relay.Core.Features.Assignments.Queries.CountAssignmentsByState;
using Relay.Core.Features.Assignments.Queries.CountPrimaryByYear;
using Relay.Core.Features.Assignments.Queries.CountSubordinates;
using Relay.Core.Features.Assignments.Contracts.Queries.ExportAssignments;
using Relay.Core.Features.Assignments.Models;
using Relay.Core.Features.Assignments.Queries.ExportAssignments;
using Relay.Core.Features.Assignments.Queries.GetActiveYearsInfo;
using Relay.Core.Features.Assignments.Queries.GetAssignmentBase;
using Relay.Core.Features.Assignments.Queries.GetAssignmentById;
using Relay.Core.Features.Assignments.Queries.GetAssignmentDetail;
using Relay.Core.Features.Assignments.Queries.GetAssignmentHierarchy;
using Relay.Core.Features.Assignments.Queries.GetAssignmentHierarchyChildren;
using Relay.Core.Features.Assignments.Contracts.Queries.GetLockImpact;
using Relay.Core.Features.Assignments.Contracts.Queries.GetHierarchy;
using Relay.Core.Features.Assignments.Contracts.Queries.ListPinnedAssignments;
using Relay.Core.Features.Assignments.Queries.GetDeleteImpact;
using Relay.Core.Features.Assignments.Queries.GetLockImpact;
using Relay.Core.Features.Assignments.Queries.GetCompletionTrend;
using Relay.Core.Features.Assignments.Contracts.Queries.GetCompletionTrend;
using Relay.Core.Features.Assignments.Queries.GetPersonalAssignmentsCounts;
using Relay.Core.Features.Assignments.Queries.GetPinnedAssignments;
using Relay.Core.Features.Assignments.Queries.GetPrimaryByYear;
using Relay.Core.Features.Assignments.Queries.GetSubordinates;
using Relay.Core.Features.Assignments.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Commands.ReassignChildrenOwner;
using Relay.Core.Features.Assignments.Contracts.Commands.ReassignChildrenOwner;
using Relay.Core.Features.Assignments.Contracts.Queries.CountChildrenOwnedBy;
using Relay.Core.Features.Assignments.Queries.CountChildrenOwnedBy;
using Relay.Core.Features.Assignments.Contracts.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Queries.GetChildrenOf;
using Relay.Core.Features.Assignments.Queries.ListAssignmentsTree;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignmentsTree;
using Relay.Core.Features.Assignments.Queries.ListAssignments;
using Relay.Core.Features.Assignments.Queries.ListPersonalAssignments;
using Relay.Core.Features.Assignments.Queries.SearchPrimaryByCode;
using Relay.Core.Features.Departments.Queries.CheckIsAnyDepartmentAdmin;
using Relay.Core.Features.Assignments;
using Relay.Core.Features.Assignments.Contracts.Commands.CreateAssignment;
using Relay.Core.Features.Assignments.Contracts.Commands.PinAssignment;
using Relay.Core.Features.Assignments.Contracts.Queries.GetAssignmentById;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;
using Relay.Core.Features.Assignments.Contracts.Queries.ListPersonalAssignments;
using Relay.Core.Features.Assignments.Contracts.Queries.GetPersonalAssignments;

using Relay.Core.Features.Assignments.Commands.Links;
using Relay.Core.Features.Assignments.Contracts.Links;
using Relay.Core.Features.Assignments.Queries.Links;
using Relay.Core.Features.Assignments.Queries.Lookup;
using Relay.Core.Features.Assignments.Queries.MentionCandidates;
using Relay.Core.Features.MyWork;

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

    /// <summary>
    /// Walls this assignment and its whole subtree off from everyone who is not involved in it,
    /// involved in an ancestor, an admin of its department, or a super-admin.
    /// </summary>
    [HttpPost("{id:int}/lock")]
    [ProducesResponseType(typeof(ChangeAssignmentLockResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ChangeAssignmentLockResponse>> LockAssignment(
        int id,
        [FromBody] AssignmentLockBody body,
        CancellationToken cancellationToken)
        => Ok(await mediator.Send(
            new ChangeAssignmentLockCommand(
                new ChangeAssignmentLockRequest
                {
                    AssignmentId = id,
                    Action = LockAction.Lock,
                    RowVersion = body.RowVersion,
                },
                User.GetGuid()),
            cancellationToken));

    /// <summary>Returns the subtree to the open department-wide default.</summary>
    [HttpPost("{id:int}/unlock")]
    [ProducesResponseType(typeof(ChangeAssignmentLockResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ChangeAssignmentLockResponse>> UnlockAssignment(
        int id,
        [FromBody] AssignmentLockBody body,
        CancellationToken cancellationToken)
        => Ok(await mediator.Send(
            new ChangeAssignmentLockCommand(
                new ChangeAssignmentLockRequest
                {
                    AssignmentId = id,
                    Action = LockAction.Unlock,
                    RowVersion = body.RowVersion,
                },
                User.GetGuid()),
            cancellationToken));

    /// <summary>
    /// The pre-lock disclosure behind the confirm dialog: how many people would lose sight of this
    /// subtree, and how many would keep it.
    /// </summary>
    [HttpGet("{id:int}/lock-impact")]
    [ProducesResponseType(typeof(GetLockImpactResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GetLockImpactResponse>> GetLockImpact(
        int id,
        CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetLockImpactQuery(id), cancellationToken));

    /// <summary>What deleting these tasks takes along (their live sub-tasks), for the confirm dialog.</summary>
    [HttpPost("delete-impact")]
    [ProducesResponseType(typeof(GetDeleteImpactResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<GetDeleteImpactResponse>> GetDeleteImpact(
        [FromBody] GetDeleteImpactRequest request,
        CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetDeleteImpactQuery(request.Ids ?? []), cancellationToken));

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

    /// <summary>
    /// The list's matches at every level as a tree under their ancestors, paged by top-level
    /// assignment. <c>skip</c>/<c>take</c> count trees.
    /// </summary>
    [HttpPost("list/tree")]
    [ProducesResponseType(typeof(ListAssignmentsTreeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ListAssignmentsTreeResponse>> ListAssignmentsTree(
        [FromBody] ListAssignmentsRequest request,
        CancellationToken cancellationToken)
        => Ok(await mediator.Send(new ListAssignmentsTreeQuery(request), cancellationToken));

    /// <summary>Counts per state for the list's filters (states and paging ignored): the segment counts.</summary>
    [HttpPost("list/counts")]
    [ProducesResponseType(typeof(AssignmentStateCounts), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AssignmentStateCounts>> CountAssignmentsByState(
        [FromBody] ListAssignmentsRequest request,
        CancellationToken cancellationToken)
        => Ok(await mediator.Send(new CountAssignmentsByStateQuery(request), cancellationToken));

    /// <summary>The list as .xlsx or CSV, with the same filters and order as on screen.</summary>
    [HttpPost("list/export")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ExportAssignments(
        [FromBody] ExportAssignmentsRequest request,
        CancellationToken cancellationToken)
        => await mediator.Send(new ExportAssignmentsQuery(request), cancellationToken);

    [HttpGet("search")]
    [EnableRateLimiting(SearchRateLimitPolicy)]
    [ProducesResponseType(typeof(IEnumerable<AssignmentBaseData>), StatusCodes.Status200OK)]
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

    /// <summary>
    /// Whether the signed-in user may edit the assignment: 200 with <c>canEdit</c> either way.
    /// (The old POST below answered "no" with 401, which means "not signed in" and logged an error
    /// in the browser for every reader.)
    /// <paramref name="departmentId"/> is ignored: the department-admin rule is judged by the assignment's own
    /// primary department, never by a department the caller names. It stays in the route for existing clients.
    /// </summary>
    [HttpGet("can-edit/{id:int}/{departmentId:int}")]
    [ProducesResponseType(typeof(CanEditAssignmentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CanEditAssignmentResponse>> GetCanEdit(
        int id,
        int departmentId,
        CancellationToken cancellationToken = default)
    {
        var canEdit = await assignmentAuthorizationService.CanEditAssignmentAsync(id, User);
        return Ok(new CanEditAssignmentResponse { CanEdit = canEdit });
    }

    /// <summary>
    /// Whether the signed-in user may create a top-level task: the client
    /// shows "New task" only then. The create itself is refused for everyone else.
    /// </summary>
    [HttpGet("can-create")]
    [ProducesResponseType(typeof(CanCreateTopLevelResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CanCreateTopLevelResponse>> GetCanCreateTopLevel()
        => Ok(new CanCreateTopLevelResponse { CanCreateTopLevel = await assignmentAuthorizationService.CanCreateTopLevelAsync(User) });

    [HttpGet("primarybase/{year:int}/{departmentId:int}")]
    [ProducesResponseType(typeof(IEnumerable<AssignmentBaseData>), StatusCodes.Status200OK)]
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
    [ProducesResponseType(typeof(GetAssignmentHierarchyResponse), StatusCodes.Status200OK)]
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
    [ProducesResponseType(typeof(List<GetAssignmentHierarchyResponse>), StatusCodes.Status200OK)]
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
    [ProducesResponseType(typeof(List<PinnedAssignmentResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> ListPinnedAssignments(
        CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(new GetPinnedAssignmentsQuery(User.GetGuid()), cancellationToken);
        return Ok(result);
    }

    [HttpPut("pin/{id:int}")]
    [ProducesResponseType(typeof(PinAssignmentResultResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(PinAssignmentResultResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(PinAssignmentResultResponse), StatusCodes.Status409Conflict)]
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

    /// <summary>Personal view's matches as a tree, as <c>list/tree</c> does for the task list.</summary>
    [HttpPost("personal/list/tree")]
    [ProducesResponseType(typeof(ListAssignmentsTreeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ListAssignmentsTreeResponse>> ListPersonalTree(
        [FromBody] ListPersonalAssingmentsRequest filters,
        CancellationToken cancellationToken = default)
    {
        filters.PersonGuid = Guid.Parse(User.GetGuid());
        return Ok(await mediator.Send(new ListPersonalAssignmentsTreeQuery(filters), cancellationToken));
    }

    /// <summary>
    /// Personal view's tiles: counts per role and state for the list's filters and search (its
    /// state, role and paging are ignored), so each number is what its list shows.
    /// </summary>
    [HttpPost("personal/list/counts")]
    [ProducesResponseType(typeof(GetPersonalAssignmentsCountsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<GetPersonalAssignmentsCountsResponse>> CountPersonal(
        [FromBody] ListPersonalAssingmentsRequest filters,
        CancellationToken cancellationToken = default)
    {
        // Always the caller's own tasks, whatever the body says.
        filters.PersonGuid = Guid.Parse(User.GetGuid());
        return Ok(await mediator.Send(new CountPersonalAssignmentsQuery(filters), cancellationToken));
    }

    /// <summary>The personal list as .xlsx or CSV, with the page's filters and order.</summary>
    [HttpPost("personal/export")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ExportPersonal(
        [FromBody] ExportPersonalAssignmentsRequest request,
        CancellationToken cancellationToken = default)
    {
        // Always the caller's own list, whatever the body says.
        request.Filters.PersonGuid = Guid.Parse(User.GetGuid());
        return await mediator.Send(new ExportPersonalAssignmentsQuery(request), cancellationToken);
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
        [FromQuery] int? year = null,
        CancellationToken cancellationToken = default)
    {
        var personGuid = Guid.Parse(User.GetGuid());
        var data = await mediator.Send(new GetPersonalAssignmentsCountsQuery(personGuid, year), cancellationToken);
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
    [ProducesResponseType(typeof(List<ListAssignmentsAssignmentResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetSubordinateAssignments(int id, CancellationToken cancellationToken = default)
    {
        var assignments = await mediator.Send(new GetSubordinatesQuery(id), cancellationToken);
        return Ok(assignments);
    }

    /// <summary>The visible children of up to 500 assignments, each row with its <c>parentId</c>.</summary>
    [HttpPost("subordinates")]
    [ProducesResponseType(typeof(List<ListAssignmentsAssignmentResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<ListAssignmentsAssignmentResponse>>> GetChildrenOf(
        [FromBody] GetChildrenOfRequest request,
        CancellationToken cancellationToken = default)
        => Ok(await mediator.Send(new GetChildrenOfQuery(request.Ids, request.DepartmentId), cancellationToken));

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
        // The mover is the caller, never the body (SEC-08).
        if (!User.TryGetGuid(out var callerGuid))
            return Unauthorized();
        data.AuthorGuid = callerGuid;

        var result = await mediator.Send(new CopyToNextYearCommand(data, force), cancellationToken);
        return Ok(result);
    }

    [HttpGet("getbasebyid/{id:int}")]
    [ProducesResponseType(typeof(AssignmentBaseData), StatusCodes.Status200OK)]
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
    [ProducesResponseType(typeof(AssignmentDetail), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetAssignmentDetail(
        int id,
        CancellationToken cancellationToken = default)
        => Ok(await DetailForCallerAsync(id, cancellationToken));

    private async Task<AssignmentDetail> DetailForCallerAsync(int id, CancellationToken cancellationToken)
    {
        var assignment = await mediator.Send(new GetAssignmentDetailQuery(id), cancellationToken);
        assignment.CanReadAttachments = await assignmentAuthorizationService.CanReadAttachmentsAsync(id, User);
        // The review buttons follow the same rules the review command enforces.
        assignment.IsReviewSubmitter = await assignmentAuthorizationService.CanSubmitForReviewAsync(id, User);
        assignment.CanSubmitForReview = assignment.IsReadyForReview && assignment.IsReviewSubmitter;
        assignment.CanApproveReview = assignment.State == AssignmentState.InReview
            && await assignmentAuthorizationService.CanApproveReviewAsync(id, User);
        assignment.CanCreateSubAssignment = await assignmentAuthorizationService.CanCreateSubAssignmentAsync(id, User);
        return assignment;
    }

    // Inline editing on the detail page. Each answers with the task as
    // it now is, so the page shows the saved state without asking again.

    private async Task<ActionResult<InlineEditResponse>> InlineAsync(int id, IRequest<byte[]> command, CancellationToken cancellationToken)
    {
        var rowVersion = await mediator.Send(command, cancellationToken);
        var added = HttpContext.RequestServices.GetService<Relay.Core.Features.Mentions.MentionOutcome>()?.AddedInformed;
        return Ok(new InlineEditResponse(rowVersion, await DetailForCallerAsync(id, cancellationToken), added is { Count: > 0 } ? added : null));
    }

    /// <summary>
    /// Changes the fields sent, each as <c>{ from, to }</c>. A field whose value is no longer
    /// <c>from</c> is a 409 carrying its current value (<c>current</c>); other people's changes to
    /// other fields never block it.
    /// </summary>
    [HttpPatch("{id:int}")]
    [ProducesResponseType(typeof(InlineEditResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<ActionResult<InlineEditResponse>> PatchAssignment(int id, [FromBody] PatchAssignmentRequest request, CancellationToken cancellationToken)
        => InlineAsync(id, new PatchAssignmentCommand(id, request), cancellationToken);

    /// <summary>Coworker or Informed gains a person.</summary>
    [HttpPost("{id:int}/people")]
    [ProducesResponseType(typeof(InlineEditResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public Task<ActionResult<InlineEditResponse>> AddPerson(int id, [FromBody] AddPersonRequest request, CancellationToken cancellationToken)
        => InlineAsync(id, new AddAssignmentPersonCommand(id, request.Guid, request.Role), cancellationToken);

    /// <summary>
    /// Coworker or Informed gains a team's members, as individuals;
    /// those already holding another role are named in <c>skipped</c>.
    /// </summary>
    [HttpPost("{id:int}/teams")]
    [ProducesResponseType(typeof(AddTeamToAssignmentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AddTeamToAssignmentResponse>> AddTeam(int id, [FromBody] AddTeamToAssignmentRequest request, CancellationToken cancellationToken)
    {
        var added = await mediator.Send(new AddTeamToAssignmentCommand(id, request.TeamId, request.Role), cancellationToken);
        return Ok(new AddTeamToAssignmentResponse(added.RowVersion, await DetailForCallerAsync(id, cancellationToken), added.Added, added.Skipped));
    }

    [HttpDelete("{id:int}/people/{guid:guid}")]
    [ProducesResponseType(typeof(InlineEditResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public Task<ActionResult<InlineEditResponse>> RemovePerson(int id, Guid guid, [FromQuery] Relationship role, CancellationToken cancellationToken)
        => InlineAsync(id, new RemoveAssignmentPersonCommand(id, guid, role), cancellationToken);

    /// <summary>The one Solver: whoever held it before steps down.</summary>
    [HttpPut("{id:int}/solver")]
    [ProducesResponseType(typeof(InlineEditResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public Task<ActionResult<InlineEditResponse>> SetSolver(int id, [FromBody] SetSolverRequest request, CancellationToken cancellationToken)
        => InlineAsync(id, new SetAssignmentSolverCommand(id, request.Guid), cancellationToken);

    /// <summary>
    /// After a Solver change: how many direct sub-tasks name <paramref name="ownerGuid"/> as Responsible,
    /// and how many of them the caller may hand to the new Solver.
    /// </summary>
    [HttpGet("{id:int}/children/owned-by/{ownerGuid:guid}")]
    [ProducesResponseType(typeof(ChildrenOwnedByResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ChildrenOwnedByResponse>> CountChildrenOwnedBy(int id, Guid ownerGuid, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new CountChildrenOwnedByQuery(id, ownerGuid), cancellationToken));

    /// <summary>
    /// The new Solver replaces the old one as Responsible of the direct sub-tasks the old one owned, as
    /// the inline Responsible edit does it, in one transaction; the ones the caller may not change are
    /// counted as skipped.
    /// </summary>
    [HttpPost("{id:int}/children/owner")]
    [ProducesResponseType(typeof(ReassignChildrenOwnerResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ReassignChildrenOwnerResponse>> ReassignChildrenOwner(int id, [FromBody] ReassignChildrenOwnerRequest request, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new ReassignChildrenOwnerCommand(id, request.FromGuid, request.ToGuid), cancellationToken));

    [HttpPost("{id:int}/tags")]
    [ProducesResponseType(typeof(InlineEditResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public Task<ActionResult<InlineEditResponse>> AddTag(int id, [FromBody] AddTagRequest request, CancellationToken cancellationToken)
        => InlineAsync(id, new AddAssignmentTagCommand(id, request.Name), cancellationToken);

    [HttpDelete("{id:int}/tags/{tagId:int}")]
    [ProducesResponseType(typeof(InlineEditResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public Task<ActionResult<InlineEditResponse>> RemoveTag(int id, int tagId, CancellationToken cancellationToken)
        => InlineAsync(id, new RemoveAssignmentTagCommand(id, tagId), cancellationToken);

    [HttpPost("{id:int}/sections")]
    [ProducesResponseType(typeof(InlineEditResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public Task<ActionResult<InlineEditResponse>> AddSection(int id, [FromBody] AddSectionRequest request, CancellationToken cancellationToken)
        => InlineAsync(id, new AddAssignmentSectionCommand(id, request.SectionId), cancellationToken);

    [HttpDelete("{id:int}/sections/{sectionId:int}")]
    [ProducesResponseType(typeof(InlineEditResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public Task<ActionResult<InlineEditResponse>> RemoveSection(int id, int sectionId, CancellationToken cancellationToken)
        => InlineAsync(id, new RemoveAssignmentSectionCommand(id, sectionId), cancellationToken);

    // "Related to". Adding and removing answer the task's links as they are now.

    [HttpGet("{id:int}/links")]
    [ProducesResponseType(typeof(List<AssignmentLinkResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<AssignmentLinkResponse>>> GetLinks(int id, CancellationToken cancellationToken)
        => await mediator.Send(new GetAssignmentLinksQuery(id), cancellationToken);

    [HttpPost("{id:int}/links")]
    [ProducesResponseType(typeof(List<AssignmentLinkResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<AssignmentLinkResponse>>> AddLink(
        int id, [FromBody] AddAssignmentLinkRequest request, CancellationToken cancellationToken)
    {
        await mediator.Send(new AddAssignmentLinkCommand(id, request.TargetId), cancellationToken);
        return await mediator.Send(new GetAssignmentLinksQuery(id), cancellationToken);
    }

    [HttpDelete("{id:int}/links/{linkId:int}")]
    [ProducesResponseType(typeof(List<AssignmentLinkResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<AssignmentLinkResponse>>> RemoveLink(int id, int linkId, CancellationToken cancellationToken)
    {
        await mediator.Send(new RemoveAssignmentLinkCommand(id, linkId), cancellationToken);
        return await mediator.Send(new GetAssignmentLinksQuery(id), cancellationToken);
    }

    /// <summary>The link picker: any level, department and year the caller may open, by name or number.</summary>
    [HttpGet("{id:int}/links/candidates")]
    [EnableRateLimiting(SearchRateLimitPolicy)]
    [ProducesResponseType(typeof(List<LinkedAssignmentResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<List<LinkedAssignmentResponse>>> SearchLinkCandidates(
        int id, [FromQuery] string? q, CancellationToken cancellationToken)
        => await mediator.Send(new SearchLinkCandidatesQuery(id, q ?? string.Empty), cancellationToken);

    /// <summary>
    /// The `#` suggestions in the editor: tasks the caller may open of the department
    /// chosen in the sidebar (<paramref name="departmentId"/>; 403 for a department they may not act for), by number or
    /// part of the title, the number first; never <paramref name="excludeId"/>, the task being written in.
    /// </summary>
    [HttpGet("lookup")]
    [EnableRateLimiting(SearchRateLimitPolicy)]
    [ProducesResponseType(typeof(List<LinkedAssignmentResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<List<LinkedAssignmentResponse>>> Lookup(
        [FromQuery] string? q, [FromQuery] int departmentId, [FromQuery] int? excludeId = null,
        [FromQuery] int take = LookupAssignmentsQuery.DefaultTake, CancellationToken cancellationToken = default)
        => await mediator.Send(new LookupAssignmentsQuery(q ?? string.Empty, departmentId, excludeId, take), cancellationToken);

    /// <summary>The `@` menu: the task's people first, then the directory.</summary>
    [HttpGet("{id:int}/mention-candidates")]
    [EnableRateLimiting(SearchRateLimitPolicy)]
    [ProducesResponseType(typeof(List<MentionCandidateResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<List<MentionCandidateResponse>>> MentionCandidates(
        int id, [FromQuery] string? q, CancellationToken cancellationToken)
        => await mediator.Send(new MentionCandidatesQuery(id, q ?? string.Empty), cancellationToken);

    /// <summary>The caller opened the detail: My work's "Viewed".</summary>
    [HttpPost("{id:int}/viewed")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RecordView(int id, CancellationToken cancellationToken)
    {
        await mediator.Send(new RecordAssignmentViewCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpGet("activeyearsinfo/{departmentId:int}")]
    [ProducesResponseType(typeof(IEnumerable<YearInfo>), StatusCodes.Status200OK)]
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
}

/// <summary>The optimistic-concurrency token the lock endpoints take, since the id is in the route.</summary>
public sealed class AssignmentLockBody
{
    public byte[] RowVersion { get; set; } = [];
}
